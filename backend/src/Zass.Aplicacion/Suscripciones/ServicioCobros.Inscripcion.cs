using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Suscripciones;

public sealed partial class ServicioCobros : IServicioCobros
{
    // -------------------------------------------- Inscripcion del fundador (RN-S7-01)

    private const string MensajeSinCupoParaPagar =
        "Primero toma tu cupo de fundador. Si tu reserva venció, vuelve a tomarlo.";

    /// <summary>
    /// Null si la persona puede pagar el plan fundador: tiene el cupo confirmado o una reserva
    /// vigente. Es la misma regla de API-76, y tampoco renueva nada.
    /// </summary>
    private string? MensajeSiFaltaElCupoParaPagar(EstadoCupoFundador? cupo) =>
        cupo is not null && (cupo.Confirmado || cupo.ReservaVigente(_reloj.Ahora))
            ? null
            : MensajeSinCupoParaPagar;

    public async Task<Resultado<IntentoDePagoDto>> IniciarInscripcionFundadorAsync(
        Guid perfilPrestadorId, string claveIdempotencia, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(claveIdempotencia))
            return Resultado.Falla<IntentoDePagoDto>(
                Fallas.Validacion, "Falta la clave de idempotencia de la solicitud.");
        if (EsClaveReservada(claveIdempotencia))
            return ClaveReservada();

        // CC-04, igual que el cobro: el doble clic devuelve el MISMO intento y no toma un
        // segundo cupo. Y como alli, solo el intento propio.
        if (await _repo.IntentoPorClaveAsync(claveIdempotencia, perfilPrestadorId, ct) is { } yaExiste)
            return await RetomarAsync(yaExiste, ct);
        if (await _repo.ClaveDeIntentoUsadaAsync(claveIdempotencia, ct))
            return ClaveAjena();

        // Se reusa el calculo por dos cosas que si importan —que el perfil exista y que el
        // plan fundador este ABIERTO (RN-S7-06)—, y por ninguna mas: el monto de una
        // inscripcion es cero y no se consulta.
        var calculo = await CalcularAsync(
            perfilPrestadorId, ServicioSuscripciones.PlanFundador, null, ct);
        if (!calculo.Exito || calculo.Valor is null)
            return Resultado.Falla<IntentoDePagoDto>(calculo.Codigo!, calculo.Mensaje!);
        var plan = calculo.Valor.Plan;

        var suscripcion = await _repo.UltimaDePrestadorAsync(perfilPrestadorId, ct);
        if (suscripcion is null)
            return Resultado.Falla<IntentoDePagoDto>(
                Fallas.Conflicto,
                "Publica tu perfil antes de tomar tu cupo: la suscripción nace al publicarlo.");

        // Esto es SOLO inscribir la tarjeta de quien ya tiene su cupo: reservado en API-69 (con
        // captcha) o confirmado (cambia de tarjeta). Sin este control, inscribir una tarjeta seria
        // otra puerta para tomar un cupo, y sin captcha.
        //
        // N3 (22-nov-2026): la reserva tiene que estar VIGENTE, y aqui NO se renueva. Si inscribir
        // renovara el plazo, bastaria con pedir una inscripcion cada media hora para retener el
        // cupo para siempre sin terminar nunca de inscribir. Vencida, se vuelve a tomar el cupo.
        var cupoPropio = await _repo.EstadoCupoFundadorDeAsync(perfilPrestadorId, ct);
        if (cupoPropio is null)
            return Resultado.Falla<IntentoDePagoDto>(
                Fallas.Conflicto,
                "Primero toma tu cupo de fundador en la página de planes; la tarjeta se inscribe después.");
        if (!cupoPropio.Confirmado && !cupoPropio.ReservaVigente(_reloj.Ahora))
            return Resultado.Falla<IntentoDePagoDto>(
                Fallas.Conflicto,
                "Tu reserva del cupo de fundador venció antes de inscribir la tarjeta. Vuelve a la "
                + "página de planes y toma tu cupo otra vez, si todavía quedan.");

        // Una reserva SIN mes gratis (quien ya pagó otro plan, o ya fue fundador y perdió el cupo) es
        // para PAGAR el plan (API-68). Inscribir la tarjeta la confirmaría sin cobrar nada. El cupo ya
        // confirmado que cambia de tarjeta sí puede inscribir.
        if (!cupoPropio.Confirmado
            && !await _suscripciones.ElCupoTieneMesGratisAsync(perfilPrestadorId, ct))
            return Resultado.Falla<IntentoDePagoDto>(
                Fallas.Conflicto,
                "Tu cupo de fundador es sin meses gratis: el siguiente paso es pagar el plan.");

        var intento = await _trabajo.EnTransaccionAsync(async t =>
        {
            if (await _repo.IntentoPorClaveAsync(claveIdempotencia, perfilPrestadorId, t) is { } carrera)
                return carrera;
            if (await _repo.ClaveDeIntentoUsadaAsync(claveIdempotencia, t))
                return ClaveAjenaEnCarrera;

            // El cupo ya esta reservado (API-69) o confirmado: aqui no se toma ni se renueva
            // (N3). Si mientras tanto se libero (lo libero la cuenta eliminada, por ejemplo), no
            // hay nada que inscribir.
            var cupo = await _repo.EstadoCupoFundadorDeAsync(perfilPrestadorId, t);
            if (cupo is null) return null;

            var nuevo = new IntentoDePago
            {
                SuscripcionId = suscripcion.Id,
                PerfilPrestadorId = perfilPrestadorId,
                PlanId = plan.Id,
                Tipo = TipoDeIntento.Inscripcion,
                // Cero meses y cero pesos: no compra nada, autoriza el cobro de despues.
                Meses = 0,
                MontoBruto = 0,
                MontoDescuento = 0,
                Monto = 0,
                Moneda = "CLP",
                CodigoCupon = null,
                Estado = EstadoIntentoPago.Pendiente,
                ClaveIdempotencia = claveIdempotencia,
                Pasarela = _pasarela.Nombre,
                CreadoEn = _reloj.Ahora,
            };
            _repo.AgregarIntento(nuevo);

            _auditor.Registrar(Auditar.Entrada(
                "inscripcion_fundador_iniciada", "intentos_de_pago", nuevo.Id, _reloj.Ahora,
                contexto: new { cupo = cupo.Numero, pasarela = _pasarela.Nombre }));

            await _trabajo.GuardarAsync(t);
            return nuevo;
        }, ct);

        if (ReferenceEquals(intento, ClaveAjenaEnCarrera)) return ClaveAjena();

        // Null solo sale de la reserva fallida: alguien se llevo el ultimo cupo entre la
        // comprobacion y la reserva.
        if (intento is null)
        {
            var estado = await _suscripciones.EstadoDelPlanFundadorAsync(ct);
            return Resultado.Falla<IntentoDePagoDto>(
                Fallas.Conflicto,
                (estado.Valor?.Mensaje ?? "El plan fundador está cerrado.")
                + " Puedes suscribirte al plan mensual.");
        }

        if (intento.ReferenciaPasarela is not null) return await RetomarAsync(intento, ct);

        return await PedirLaInscripcionAsync(intento, plan, nueva: true, ct);
    }

    /// <summary>
    /// La salida a internet de la inscripcion. Hermana de <see cref="PedirElCobroAsync"/>,
    /// y separada por la misma razon que lo estan en el puerto: aqui no se cobra nada.
    ///
    /// <para>
    /// Hasta el 14-nov-2026 esta llamada era <c>IniciarCobroAsync</c> con monto cero, y la
    /// pasarela la rechazaba con «No se puede cobrar un monto de cero»: el boton «Quiero mi
    /// cupo» devolvia 400 y NADIE podia tomar un cupo fundador. Las 1.650 pruebas estaban en
    /// verde porque el doble de pruebas no tenia la guarda que si tiene la pasarela de
    /// verdad. Por eso el doble la tiene desde hoy.
    /// </para>
    /// </summary>
    private async Task<Resultado<IntentoDePagoDto>> PedirLaInscripcionAsync(
        IntentoDePago intento, Plan plan, bool nueva, CancellationToken ct)
    {
        var correo = await _repo.CorreoDelUsuarioDePerfilAsync(intento.PerfilPrestadorId, ct);
        var inscripcion = await _pasarela.IniciarInscripcionAsync(
            new SolicitudDeInscripcion(
                IntentoDePagoId: intento.Id,
                Descripcion: $"ZASS! {plan.Nombre} - inscripcion del medio de pago")
            {
                CorreoDelPagador = correo,
            },
            ct);

        if (!inscripcion.Exito || inscripcion.Valor is null)
            return Resultado.Falla<IntentoDePagoDto>(
                inscripcion.Codigo ?? Fallas.ReglaDeNegocio,
                inscripcion.Mensaje ?? "La pasarela de pagos no respondió. Vuelve a intentarlo.");

        intento.ReferenciaPasarela = inscripcion.Valor.ReferenciaPasarela;
        intento.UrlParaPagar = inscripcion.Valor.UrlParaPagar;
        await _trabajo.GuardarAsync(ct);

        return Resultado.Ok(ADto(intento, plan.Codigo, nueva));
    }

    /// <summary>
    /// CC-04: la clave existe, pero es de OTRO perfil. Conflicto neutro: no dice de quien es
    /// ni devuelve su intento (antes salia entero, con su UrlParaPagar), y se responde antes
    /// de llegar al indice unico <c>ux_intento_pago_clave</c>, que lo convertiria en un 500.
    /// </summary>
    /// <summary>
    /// CC-04. Las claves de <c>intentos_de_pago</c> las ponen DOS autores en la misma columna:
    /// el cliente (API-68, API-76) y el servidor (el cobro automatico,
    /// <see cref="ClaveDeCobroAutomatico"/>). El espacio del servidor se reserva: si un
    /// cliente pudiera crear un intento con la clave <c>cobro-automatico:{suscripcion}:{periodo}</c>
    /// de OTRA persona, el indice unico <c>ux_intento_pago_clave</c> y la comprobacion de
    /// «ya existe» harian que el cobro automatico de esa persona se saltara (auditoria del
    /// 21-nov-2026). Filtrar por dueño en el cobro automatico no basta: el indice unico es
    /// global y el INSERT chocaria igual. Por eso se cierra la puerta de entrada.
    ///
    /// <para>
    /// Sin distinguir mayusculas: una variante en mayusculas no choca con el indice, pero
    /// tampoco es una clave que un cliente legitimo genere, y rechazarla no cuesta nada.
    /// </para>
    /// </summary>
    public static bool EsClaveReservada(string clave) =>
        PrefijosReservados.Any(p => clave.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    /// <summary>Los prefijos que solo escribe el servidor en <c>intentos_de_pago</c>.</summary>
    private static readonly string[] PrefijosReservados = [PrefijoCobroAutomatico];

    private static Resultado<IntentoDePagoDto> ClaveReservada() => Resultado.Falla<IntentoDePagoDto>(
        Fallas.Validacion,
        "La clave de idempotencia usa un prefijo reservado del servidor. Genera otra (por ejemplo, un UUID).");

    private static Resultado<IntentoDePagoDto> ClaveAjena() => Resultado.Falla<IntentoDePagoDto>(
        Fallas.Conflicto,
        "No pudimos procesar esta solicitud de pago. Vuelve a cargar la página e inténtalo de nuevo.");

    /// <summary>
    /// La marca con que la transaccion avisa «la clave aparecio, y es ajena». No es un intento:
    /// nunca se guarda, solo se compara por referencia. Hace falta porque el null de esa
    /// transaccion ya significa otra cosa (la reserva del cupo fallo).
    /// </summary>
    private static readonly IntentoDePago ClaveAjenaEnCarrera = new();

    private static IntentoDePagoDto ADto(IntentoDePago i, string codigoPlan, bool nueva) =>
        new(i.Id, codigoPlan, i.MontoBruto, i.MontoDescuento, i.Monto, i.CodigoCupon,
            i.Estado.ToString(), i.UrlParaPagar, i.ReferenciaPasarela, nueva);
}
