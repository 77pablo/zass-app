using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Suscripciones;

public sealed partial class ServicioCobros : IServicioCobros
{
    // ------------------------------------------------------------- Iniciar

    public async Task<Resultado<IntentoDePagoDto>> IniciarAsync(
        IniciarCobroCmd cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.ClaveIdempotencia))
            return Resultado.Falla<IntentoDePagoDto>(
                Fallas.Validacion, "Falta la clave de idempotencia de la solicitud.");
        if (EsClaveReservada(cmd.ClaveIdempotencia))
            return ClaveReservada();

        // CC-04, antes de abrir nada: el doble envio devuelve el MISMO intento. Se vuelve
        // a comprobar dentro de la transaccion, porque entre esta lectura y el INSERT cabe
        // otra solicitud con la misma clave. Solo cuenta el intento PROPIO: una clave que ya
        // uso otro prestador es un conflicto, y no se devuelve nada de ese intento.
        if (await _repo.IntentoPorClaveAsync(cmd.ClaveIdempotencia, cmd.PerfilPrestadorId, ct) is { } yaExiste)
            return await RetomarAsync(yaExiste, ct);
        if (await _repo.ClaveDeIntentoUsadaAsync(cmd.ClaveIdempotencia, ct))
            return ClaveAjena();

        var calculo = await CalcularAsync(cmd.PerfilPrestadorId, cmd.CodigoPlan, cmd.CodigoCupon, ct);
        if (!calculo.Exito || calculo.Valor is null)
            return Resultado.Falla<IntentoDePagoDto>(calculo.Codigo!, calculo.Mensaje!);
        var c = calculo.Valor;

        // Se paga SOBRE la suscripcion que ya tiene: la prueba se extiende, la vencida
        // revive. Sin suscripcion no hay nada que extender, y eso pasa cuando el perfil
        // todavia no se publico (API-22 es quien arranca la prueba).
        var suscripcion = await _repo.UltimaDePrestadorAsync(cmd.PerfilPrestadorId, ct);
        if (suscripcion is null)
            return Resultado.Falla<IntentoDePagoDto>(
                Fallas.Conflicto,
                "Publica tu perfil antes de pagar: la suscripción nace al publicarlo.");

        // 22-nov-2026: pagar el plan fundador exige un cupo propio, tomado por API-69 (con
        // captcha). Aqui no se reserva ni se renueva nada (igual que API-76).
        if (c.Plan.Codigo == ServicioSuscripciones.PlanFundador
            && MensajeSiFaltaElCupoParaPagar(
                await _repo.EstadoCupoFundadorDeAsync(cmd.PerfilPrestadorId, ct)) is { } sinCupo)
            return Resultado.Falla<IntentoDePagoDto>(Fallas.Conflicto, sinCupo);

        // RN-S7-08 (22-nov-2026). «Ya canjeo» se mira arriba, pero el canje nace al PAGAR: sin
        // esto se podian abrir dos intentos con el mismo cupon y pagar los dos. Se rechaza el
        // segundo mientras el primero siga Pendiente y reciente. NO se anula el anterior: puede
        // estar pagandose en otra pestaña, y anularlo es justo como un pago se queda sin
        // acreditar. Pasada la ventana se deja pasar (un intento abandonado no puede bloquear
        // el cupon para siempre); si aun asi se pagan los dos, la confirmacion acredita los
        // dos y crea UN canje (ver ResolverAsync).
        if (c.Cupon is not null
            && await _repo.HayIntentoConCuponPendienteAsync(
                cmd.PerfilPrestadorId, _reloj.Ahora - VentanaDeIntentoConCupon, ct))
            return Resultado.Falla<IntentoDePagoDto>(
                Fallas.Conflicto,
                "Ya tienes un pago con código de descuento en curso. Termínalo o espera "
                + $"{(int)VentanaDeIntentoConCupon.TotalMinutes} minutos para empezar otro.");

        var intento = await _trabajo.EnTransaccionAsync(async t =>
        {
            if (await _repo.IntentoPorClaveAsync(cmd.ClaveIdempotencia, cmd.PerfilPrestadorId, t) is { } carrera)
                return carrera;
            if (await _repo.ClaveDeIntentoUsadaAsync(cmd.ClaveIdempotencia, t))
                return ClaveAjenaEnCarrera;

            // El cupo fundador YA NO se reserva aqui (22-nov-2026): este endpoint no lleva captcha,
            // y reservar desde aqui era una puerta para tomar cupos sin el. Solo se paga con un
            // cupo propio vigente o confirmado, tomado por API-69. Se vuelve a mirar dentro de la
            // transaccion: entre la lectura de arriba y este punto la reserva pudo vencer.
            if (c.Plan.Codigo == ServicioSuscripciones.PlanFundador
                && MensajeSiFaltaElCupoParaPagar(
                    await _repo.EstadoCupoFundadorDeAsync(cmd.PerfilPrestadorId, t)) is not null)
                return null;

            var nuevo = new IntentoDePago
            {
                SuscripcionId = suscripcion.Id,
                PerfilPrestadorId = cmd.PerfilPrestadorId,
                PlanId = c.Plan.Id,
                Meses = MesesPorCobro,
                MontoBruto = c.Plan.PrecioMensual,
                MontoDescuento = c.Descuento,
                Monto = c.Total,
                Moneda = "CLP",
                CodigoCupon = c.Cupon?.Codigo,
                Estado = EstadoIntentoPago.Pendiente,
                ClaveIdempotencia = cmd.ClaveIdempotencia,
                Pasarela = _pasarela.Nombre,
                CreadoEn = _reloj.Ahora,
            };
            _repo.AgregarIntento(nuevo);

            _auditor.Registrar(Auditar.Entrada(
                "cobro_iniciado", "intentos_de_pago", nuevo.Id, _reloj.Ahora,
                contexto: new
                {
                    plan = c.Plan.Codigo,
                    monto = nuevo.Monto,
                    descuento = nuevo.MontoDescuento,
                    pasarela = _pasarela.Nombre,
                }));

            await _trabajo.GuardarAsync(t);
            return nuevo;
        }, ct);

        if (ReferenceEquals(intento, ClaveAjenaEnCarrera)) return ClaveAjena();

        // Null solo sale de la comprobacion del cupo dentro de la transaccion: la reserva
        // vencio o el cupo se libero entre la lectura previa y el cobro.
        if (intento is null)
            return Resultado.Falla<IntentoDePagoDto>(Fallas.Conflicto, MensajeSinCupoParaPagar);

        // Si ya tenia referencia es porque la transaccion devolvio uno de la carrera.
        if (intento.ReferenciaPasarela is not null)
            return await RetomarAsync(intento, ct);

        return await PedirElCobroAsync(intento, c.Plan, nueva: true, ct);
    }

    /// <summary>
    /// La unica salida a internet. Va FUERA de la transaccion a proposito: una llamada de
    /// red dentro de una transaccion abierta deja una fila bloqueada el tiempo que tarde
    /// la pasarela en contestar, que no es tiempo que controlemos.
    ///
    /// Si la pasarela no contesta, el intento queda Pendiente y SIN referencia. Reintentar
    /// con la misma clave vuelve a pedirselo sin crear un segundo cobro, que es justo lo
    /// que hace falta cuando la caida fue de ellos.
    /// </summary>
    private async Task<Resultado<IntentoDePagoDto>> PedirElCobroAsync(
        IntentoDePago intento, Plan plan, bool nueva, CancellationToken ct)
    {
        var correo = await _repo.CorreoDelUsuarioDePerfilAsync(intento.PerfilPrestadorId, ct);
        var cobro = await _pasarela.IniciarCobroAsync(
            new SolicitudDeCobro(
                IntentoDePagoId: intento.Id,
                Monto: intento.Monto,
                Moneda: intento.Moneda,
                Descripcion: $"ZASS! {plan.Nombre} - {MesesPorCobro} mes")
            {
                CorreoDelPagador = correo,
            },
            ct);

        if (!cobro.Exito || cobro.Valor is null)
            return Resultado.Falla<IntentoDePagoDto>(
                cobro.Codigo ?? Fallas.ReglaDeNegocio,
                cobro.Mensaje ?? "La pasarela de pagos no respondió. Vuelve a intentarlo.");

        intento.ReferenciaPasarela = cobro.Valor.ReferenciaPasarela;
        intento.UrlParaPagar = cobro.Valor.UrlParaPagar;
        await _trabajo.GuardarAsync(ct);

        return Resultado.Ok(ADto(intento, plan.Codigo, nueva));
    }

    /// <summary>
    /// La respuesta a un envio repetido. Si el intento se quedo sin referencia (la pasarela
    /// no contesto la vez anterior) se le vuelve a pedir; si ya la tenia, se devuelve tal
    /// cual y nadie cobra dos veces.
    /// </summary>
    private async Task<Resultado<IntentoDePagoDto>> RetomarAsync(
        IntentoDePago intento, CancellationToken ct)
    {
        var plan = await _repo.PlanPorIdAsync(intento.PlanId, ct);
        var codigo = plan?.Codigo ?? "desconocido";

        // Un intento de inscripcion se reintenta INSCRIBIENDO. Pedirle un cobro aqui seria
        // el mismo defecto por la puerta de atras: la pasarela anterior no contesto, se
        // vuelve a intentar, y la segunda vez falla por monto cero.
        if (intento.Estado == EstadoIntentoPago.Pendiente && intento.ReferenciaPasarela is null
            && plan is not null)
            return intento.Tipo == TipoDeIntento.Inscripcion
                ? await PedirLaInscripcionAsync(intento, plan, nueva: false, ct)
                : await PedirElCobroAsync(intento, plan, nueva: false, ct);

        return Resultado.Ok(ADto(intento, codigo, nueva: false));
    }
}
