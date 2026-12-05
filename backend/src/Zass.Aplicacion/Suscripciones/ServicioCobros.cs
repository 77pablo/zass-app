using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Suscripciones;

/// <summary>
/// MOD-13 - S7. El cobro de la mensualidad, con la pasarela detras de un puerto.
///
/// <para>
/// Lo que este servicio NO hace, y es deliberado: no sabe quien cobra. No hay aqui ni un
/// nombre de pasarela, ni un token, ni una direccion de internet. Todo eso vive en el
/// adaptador de <see cref="IPasarelaDePagos"/>. El dia que Pablo elija entre Transbank,
/// Flow y Mercado Pago, este archivo no cambia.
/// </para>
///
/// <para>
/// Lo que SI hace, y tampoco puede estar en el adaptador: fijar el precio. El monto se
/// calcula y se guarda ANTES de salir a internet, y lo que conteste la pasarela se
/// compara contra ese numero guardado. Sin eso, quien manipule la vuelta del navegador
/// compra un mes por un peso.
/// </para>
/// </summary>
public sealed class ServicioCobros : IServicioCobros
{
    /// <summary>
    /// Lo que se le cobra a la persona cada vez. Un mes, siempre. No hay plan anual ni
    /// descuento por pagar varios meses: lo prometido es «cancela cuando quieras», y
    /// cobrar seis meses por adelantado lo volveria mentira.
    /// </summary>
    public const short MesesPorCobro = 1;

    /// <summary>
    /// Mientras un intento con cupon siga Pendiente y tenga menos de esto, no se abre otro con
    /// cupon para el mismo perfil. Es la reserva del cupo fundador (25 min) con margen.
    /// </summary>
    public static readonly TimeSpan VentanaDeIntentoConCupon = TimeSpan.FromMinutes(30);

    private readonly IRepositorioSuscripciones _repo;
    private readonly IServicioSuscripciones _suscripciones;
    private readonly IPasarelaDePagos _pasarela;
    private readonly IUnidadDeTrabajo _trabajo;
    private readonly IRelojSistema _reloj;
    private readonly IAuditor _auditor;

    public ServicioCobros(
        IRepositorioSuscripciones repo, IServicioSuscripciones suscripciones,
        IPasarelaDePagos pasarela, IUnidadDeTrabajo trabajo, IRelojSistema reloj,
        IAuditor auditor)
    {
        _repo = repo;
        _suscripciones = suscripciones;
        _pasarela = pasarela;
        _trabajo = trabajo;
        _reloj = reloj;
        _auditor = auditor;
    }

    /// <summary>
    /// Los codigos se escriben en mayusculas y sin espacios. Quien escribe su cupon en un
    /// telefono no tiene por que acertar con las mayusculas.
    /// </summary>
    public static string NormalizarCupon(string codigo) =>
        codigo.Trim().ToUpperInvariant();

    // ------------------------------------------------------------- Cotizar

    public async Task<Resultado<CotizacionDto>> CotizarAsync(
        Guid perfilPrestadorId, string codigoPlan, string? codigoCupon,
        CancellationToken ct = default)
    {
        var calculo = await CalcularAsync(perfilPrestadorId, codigoPlan, codigoCupon, ct);
        if (!calculo.Exito || calculo.Valor is null)
            return Resultado.Falla<CotizacionDto>(calculo.Codigo!, calculo.Mensaje!);

        var c = calculo.Valor;
        return Resultado.Ok(new CotizacionDto(
            CodigoPlan: c.Plan.Codigo,
            NombrePlan: c.Plan.Nombre,
            PrecioMensual: c.Plan.PrecioMensual,
            Descuento: c.Descuento,
            Total: c.Total,
            Cupon: c.Cupon?.Codigo,
            PorcentajeDescuento: c.Cupon?.PorcentajeDescuento,
            EsElPrimerMesQueSePaga: c.EsElPrimerMesQueSePaga,
            Detalle: c.Detalle()));
    }

    /// <summary>
    /// El calculo del precio, en UN sitio. Lo usan la cotizacion y el inicio del cobro: si
    /// cada uno lo hiciera por su cuenta, la pantalla podria mostrar un precio y el cobro
    /// salir con otro, y nadie se enteraria hasta que alguien reclamara.
    /// </summary>
    private async Task<Resultado<Calculo>> CalcularAsync(
        Guid perfilPrestadorId, string codigoPlan, string? codigoCupon, CancellationToken ct)
    {
        var ahora = _reloj.Ahora;

        if (!await _repo.ExistePerfilPrestadorAsync(perfilPrestadorId, ct))
            return Resultado.Falla<Calculo>(
                Fallas.NoEncontrado, "Ese perfil de prestador no existe.");

        var plan = await _repo.PlanPorCodigoAsync((codigoPlan ?? "").Trim().ToLowerInvariant(), ct);
        if (plan is null)
            return Resultado.Falla<Calculo>(Fallas.NoEncontrado, "Ese plan no existe.");

        // El plan de prueba no se cobra: es el mes gratis con el que empieza la cuenta.
        // Dejar pasar un cobro de cero crearia un intento que ninguna pasarela aceptaria.
        if (plan.PrecioMensual <= 0)
            return Resultado.Falla<Calculo>(
                Fallas.Validacion,
                $"El plan «{plan.Nombre}» no se paga: es el periodo de prueba.");

        // El cierre al cupo 50, dicho antes de cobrar nada. Quien YA tiene su cupo pasa
        // igual: el precio de lanzamiento es suyo mientras mantenga la suscripcion, y eso
        // vale tambien cuando ya no quedan cupos para nadie mas.
        if (plan.Codigo == ServicioSuscripciones.PlanFundador
            && await _repo.CupoFundadorDeAsync(perfilPrestadorId, ct) is null)
        {
            var estado = await _suscripciones.EstadoDelPlanFundadorAsync(ct);
            if (!estado.Exito) return Resultado.Falla<Calculo>(estado.Codigo!, estado.Mensaje!);
            if (!estado.Valor!.Abierto)
                return Resultado.Falla<Calculo>(
                    Fallas.Conflicto,
                    estado.Valor.Mensaje + " Puedes suscribirte al plan mensual.");
        }

        var yaPago = await _repo.TuvoMesPagadoAsync(perfilPrestadorId, ct);

        Cupon? cupon = null;
        var descuento = 0;
        if (!string.IsNullOrWhiteSpace(codigoCupon))
        {
            var codigo = NormalizarCupon(codigoCupon);
            cupon = await _repo.CuponPorCodigoAsync(codigo, ct);

            if (cupon is null)
                return Resultado.Falla<Calculo>(
                    Fallas.NoEncontrado, "Ese código de descuento no existe.");

            if (!cupon.Sirve(ahora))
                return Resultado.Falla<Calculo>(
                    Fallas.Validacion, "Ese código de descuento ya no está vigente.");

            // Una sola vez por cuenta (decision de Pablo, 12-nov-2026).
            if (await _repo.YaCanjeoCuponAsync(perfilPrestadorId, ct))
                return Resultado.Falla<Calculo>(
                    Fallas.Conflicto, "Esta cuenta ya usó un código de descuento.");

            // El descuento es del primer mes PAGADO, que no es el primer mes de la cuenta:
            // el primero es la prueba gratuita de 30 dias. Quien ya pago uno, ya lo gasto.
            if (yaPago)
                return Resultado.Falla<Calculo>(
                    Fallas.Conflicto,
                    "El descuento es para el primer mes que se paga, y esta cuenta ya pagó uno.");

            descuento = cupon.DescuentoSobre(plan.PrecioMensual);
        }

        return Resultado.Ok(new Calculo(plan, cupon, descuento, !yaPago));
    }

    private sealed record Calculo(
        Plan Plan, Cupon? Cupon, int Descuento, bool EsElPrimerMesQueSePaga)
    {
        public int Total => Plan.PrecioMensual - Descuento;

        public string Detalle() => Cupon is null
            ? $"{Plan.Nombre}: ${Plan.PrecioMensual} al mes."
            : $"{Plan.Nombre}: ${Plan.PrecioMensual} al mes, menos {Cupon.PorcentajeDescuento} % "
              + $"del primer mes con el código {Cupon.Codigo}. Pagas ${Total}.";
    }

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

    // -------------------------------------------- El cobro del vencimiento (C3)

    /// <summary>
    /// Con cuanta antelacion se cobra, en dias.
    ///
    /// <para>
    /// NO es un calendario nuevo: es el umbral de aviso mas grande que ya existe
    /// (<see cref="ServicioSuscripciones.DiasDeAviso"/>). Se cobra el dia en que la
    /// suscripcion entra en «por vencer», no el dia del vencimiento, por dos razones que
    /// valen plata:
    /// </para>
    ///
    /// <list type="number">
    /// <item>Un rechazo deja margen. Cobrar el ultimo dia convierte una tarjeta sin saldo
    /// en desaparecer de la busqueda (RN-S3-09) el mismo dia, sin que nadie se enterara.
    /// Cobrando aqui, al rechazo le quedan los dias del umbral, y el aviso del umbral
    /// pequeño —el de 1 dia, que ya existe y ya se manda— llega como ultima llamada
    /// porque un cobro rechazado no mueve <c>VigenteHasta</c>.</item>
    /// <item>Cobrar antes no regala ni quita dias:
    /// <see cref="IServicioSuscripciones.RegistrarPeriodoPagadoAsync"/> suma el mes SOBRE
    /// lo que quedaba, asi que quien se adelanta una semana sigue teniendo su mes
    /// completo.</item>
    /// </list>
    ///
    /// <para>
    /// Y un efecto que es correcto y conviene saber: a quien se le cobra bien ya no le
    /// llega el aviso de «te queda poco», porque deja de estar por vencer. Avisarle de un
    /// vencimiento que acabamos de pagar seria mentirle.
    /// </para>
    /// </summary>
    public static int DiasAntesDeVencer => ServicioSuscripciones.DiasDeAviso.Max();

    private const string PrefijoCobroAutomatico = "cobro-automatico:";

    /// <summary>
    /// CC-04. La clave del cobro automatico, determinista: la suscripcion y el periodo
    /// que se esta cobrando.
    ///
    /// <para>
    /// No la pone un cliente porque aqui no hay cliente: la pone el servidor, y por eso
    /// tiene que salir siempre igual de los mismos datos. Correr el trabajo dos veces el
    /// mismo dia produce la MISMA clave, y entonces el segundo intento no nace: lo para
    /// la comprobacion de abajo y, si dos replicas entran a la vez, lo para el indice
    /// unico <c>ux_intento_pago_clave</c>, que es la garantia de verdad.
    /// </para>
    ///
    /// <para>
    /// El periodo es <c>VigenteHasta</c>, no la fecha de hoy: con la fecha de hoy, correr
    /// el trabajo dos dias seguidos dentro de la ventana de cobro daria dos claves
    /// distintas y cobraria dos veces el mismo mes. Y como un cobro bueno mueve
    /// <c>VigenteHasta</c> un mes, el mes siguiente la clave cambia sola.
    /// </para>
    /// </summary>
    public static string ClaveDeCobroAutomatico(Guid suscripcionId, DateTime vigenteHasta) =>
        $"{PrefijoCobroAutomatico}{suscripcionId:D}:{vigenteHasta:yyyy-MM-dd}";

    /// <summary>
    /// ES-1. La clave del reintento diario tras un rechazo: la del periodo mas el DIA en que
    /// se reintenta, en hora de Chile. Una por dia y por periodo, por la misma razon que la de
    /// arriba: correr el trabajo dos veces el mismo dia reintenta UNA vez. Comparte el prefijo
    /// con la del periodo, y asi <see cref="IRepositorioSuscripciones.IntentosPorPrefijoDeClaveAsync"/>
    /// trae juntos el cobro y sus reintentos.
    /// </summary>
    public static string ClaveDeReintento(string claveDelPeriodo, DateOnly dia) =>
        $"{claveDelPeriodo}:reintento:{dia:yyyy-MM-dd}";

    public async Task<ResumenDeCobros> CobrarVencimientosAsync(CancellationToken ct = default)
    {
        // La misma consulta que usa el aviso, con el mismo umbral. Si algun dia cambia
        // DiasDeAviso, el cobro se mueve con el y no se queda en otro calendario.
        var porVencerDto = await _suscripciones.PorVencerAsync(DiasAntesDeVencer, ct);

        var contadores = new ContadoresCobro();

        // Procesar suscripciones por vencer (cobro normal)
        // Primero traemos las suscripciones completas
        var porVencer = new List<Suscripcion>();
        foreach (var dto in porVencerDto)
        {
            var s = await _repo.PorIdAsync(dto.SuscripcionId, ct);
            if (s is not null) porVencer.Add(s);
        }
        await ProcesarSuscripcionesAsync(porVencer, esCobroTardio: false, ct, contadores);

        // Procesar suscripciones vencidas en los ultimos 7 dias (cobro tardio)
        // RN-S7-16: si el trabajo diario no corrio y una suscripcion Activa con medio
        // de pago inscrito vencio hace 7 dias o menos, se cobra una vez al despertar.
        var ahora = _reloj.Ahora;
        var desde = ahora.AddDays(-7);
        var vencidas = await _repo.ActivasVencidasDesdeAsync(desde, ahora, ct);
        await ProcesarSuscripcionesAsync(vencidas, esCobroTardio: true, ct, contadores);

        // Los contadores de arriba son numeros y nada mas: este resumen lo lee cualquiera
        // que mire trabajos_de_fondo (S7 §6).
        await _trabajo.GuardarAsync(ct);
        return new ResumenDeCobros(
            contadores.Cobradas, contadores.Rechazadas, contadores.SinMedio, contadores.YaIntentadas, contadores.ParaRevisar);
    }

    /// <summary>
    /// Contadores mutables para el procesamiento de cobros.
    /// Evita problemas con records inmutables y ref en metodos async.
    /// </summary>
    private sealed class ContadoresCobro
    {
        public int Cobradas { get; set; }
        public int Rechazadas { get; set; }
        public int SinMedio { get; set; }
        public int YaIntentadas { get; set; }
        public int ParaRevisar { get; set; }
    }

    /// <summary>
    /// Procesa una lista de suscripciones para cobro (normal o tardio).
    /// Extrae la logica comun para no duplicar codigo.
    /// </summary>
    private async Task ProcesarSuscripcionesAsync(
        IReadOnlyList<Suscripcion> suscripciones,
        bool esCobroTardio,
        CancellationToken ct,
        ContadoresCobro contadores)
    {
        var ahora = _reloj.Ahora;
        foreach (var s in suscripciones)
        {
            // La persona cancelo la renovacion (API-78), o su cuenta ya no existe o esta
            // suspendida: no se cobra (22-nov-2026). Hasta entonces el filtro era solo estado y
            // fecha, y a quien eliminaba su cuenta se le seguia cobrando con la tarjeta guardada.
            if (s.RenovacionCancelada) continue;
            if (await _repo.EstadoDeCuentaDePerfilAsync(s.PerfilPrestadorId, ct)
                is null or EstadoCuenta.Eliminada or EstadoCuenta.Suspendida)
            {
                _auditor.Registrar(Auditar.Entrada(
                    "cobro_omitido_cuenta_no_activa", "suscripciones", s.Id, _reloj.Ahora));
                continue;
            }

            var plan = await _repo.PlanPorIdAsync(s.PlanId, ct);
            if (plan is null) continue;

            // El precio sale del MISMO sitio que la cotizacion y el cobro a mano, y sin
            // cupon: un codigo de descuento lo escribe una persona, y aqui no hay nadie
            // escribiendo. Esto tambien es lo que descarta, sin contarlo, a quien esta en
            // el plan de prueba: ese mes es gratis y no se cobra nunca.
            var calculo = await CalcularAsync(s.PerfilPrestadorId, plan.Codigo, null, ct);
            if (!calculo.Exito || calculo.Valor is null)
            {
                // ES-1. El fundador que perdio su cupo no se cobra al precio fundador: el
                // calculo lo rechaza. Antes se saltaba en silencio; ahora queda en la
                // auditoria, que es como se ve en vez de taparse.
                if (plan.Codigo == ServicioSuscripciones.PlanFundador)
                    _auditor.Registrar(Auditar.Entrada(
                        "cobro_omitido_fundador_sin_cupo", "suscripciones", s.Id, _reloj.Ahora));
                continue;
            }

            // Con QUE se cobra. La suscripcion tiene que traer la referencia del medio de
            // pago que la persona inscribio; sin ella no hay contra que cobrar y NO se
            // supone nada. Se cuenta y se audita, que es como un agujero se ve en vez de
            // taparse: hoy esta columna no la escribe nadie (ver el informe de C3).
            if (string.IsNullOrWhiteSpace(s.ReferenciaPasarela))
            {
                contadores.SinMedio++;
                var dias = esCobroTardio ? (int)(ahora - s.VigenteHasta).TotalDays : s.DiasRestantes(ahora);
                _auditor.Registrar(Auditar.Entrada(
                    "cobro_sin_medio_inscrito", "suscripciones", s.Id, _reloj.Ahora,
                    contexto: new { diasRestantes = dias }));
                continue;
            }

            var clave = ClaveDeCobroAutomatico(s.Id, s.VigenteHasta);

            // Ya hubo un intento para esta suscripcion y este periodo.
            //
            // ES-1 (decision de Pablo, 20-nov-2026): si TODOS los de este periodo fueron
            // rechazados, hay gracia hasta el vencimiento con un reintento por dia. Si alguno
            // esta Pendiente (la pasarela no contesto: no se sabe si cobro) o Pagado, no se
            // reintenta: reintentar a ciegas lo que no se sabe si se cobro es como se cobra
            // dos veces. El cobro tardio (RN-S7-16) no reintenta: la gracia termina al vencer.
            var previos = await _repo.IntentosPorPrefijoDeClaveAsync(clave, ct);
            var reintento = false;
            if (previos.Count > 0)
            {
                if (esCobroTardio || previos.Any(i => i.Estado != EstadoIntentoPago.Fallido))
                {
                    contadores.YaIntentadas++;
                    continue;
                }

                // Uno por dia, contando el primer intento: si el rechazo fue HOY (en hora de
                // Chile), la segunda corrida de hoy no reintenta. La clave del reintento es la
                // garantia si dos procesos llegan a la vez; el dia de creacion cubre el caso
                // del cobro original, que no lleva el sufijo.
                var hoy = HoraDeChile.DiaLocal(ahora);
                clave = ClaveDeReintento(clave, hoy);
                if (previos.Any(i => i.ClaveIdempotencia == clave
                                     || HoraDeChile.DiaLocal(i.CreadoEn) == hoy))
                {
                    contadores.YaIntentadas++;
                    continue;
                }
                reintento = true;
            }

            var intento = await _trabajo.EnTransaccionAsync(async t =>
            {
                // Entre la lectura de arriba y este INSERT cabe otra corrida, igual que en
                // IniciarAsync.
                if (await _repo.ClaveDeIntentoUsadaAsync(clave, t))
                    return (IntentoDePago?)null;

                var nuevo = new IntentoDePago
                {
                    SuscripcionId = s.Id,
                    PerfilPrestadorId = s.PerfilPrestadorId,
                    PlanId = plan.Id,
                    Meses = MesesPorCobro,
                    MontoBruto = plan.PrecioMensual,
                    MontoDescuento = 0,
                    Monto = calculo.Valor.Total,
                    Moneda = "CLP",
                    CodigoCupon = null,
                    Estado = EstadoIntentoPago.Pendiente,
                    ClaveIdempotencia = clave,
                    Pasarela = _pasarela.Nombre,
                    CreadoEn = _reloj.Ahora,
                };
                _repo.AgregarIntento(nuevo);

                // El cupo fundador NO se toca: quien renueva ya lo tiene confirmado, y
                // volverle a poner plazo de reserva seria arriesgarse a que el trabajo
                // diario se lo suelte.
                var dias = esCobroTardio ? (int)(ahora - s.VigenteHasta).TotalDays : s.DiasRestantes(ahora);
                _auditor.Registrar(Auditar.Entrada(
                    "cobro_automatico_iniciado", "intentos_de_pago", nuevo.Id, _reloj.Ahora,
                    contexto: new
                    {
                        plan = plan.Codigo,
                        monto = nuevo.Monto,
                        diasRestantes = dias,
                        pasarela = _pasarela.Nombre,
                        cobro_tardio = esCobroTardio,
                        reintento,
                    }));

                // RN-S7-16: auditoria especifica para cobro tardio (se crea al iniciar el intento)
                if (esCobroTardio)
                {
                    _auditor.Registrar(Auditar.Entrada(
                        "cobro_tardio", "suscripciones", s.Id, _reloj.Ahora,
                        contexto: new { diasDeAtraso = dias }));
                }

                await _trabajo.GuardarAsync(t);
                return nuevo;
            }, ct);

            if (intento is null)
            {
                contadores.YaIntentadas++;
                continue;
            }

            // La salida a internet, FUERA de la transaccion, por lo mismo que en
            // PedirElCobroAsync: una llamada de red con una transaccion abierta deja filas
            // bloqueadas el tiempo que tarde la pasarela en contestar.
            var correo = await _repo.CorreoDelUsuarioDePerfilAsync(s.PerfilPrestadorId, ct);
            var cobro = await _pasarela.CobrarAsync(
                new SolicitudDeCobro(
                    IntentoDePagoId: intento.Id,
                    Monto: intento.Monto,
                    Moneda: intento.Moneda,
                    Descripcion: $"ZASS! {plan.Nombre} - {MesesPorCobro} mes")
                {
                    MedioInscrito = s.ReferenciaPasarela,
                    CorreoDelPagador = correo,
                },
                ct);

            // La pasarela no contesto: no se sabe si cobro. El intento se queda Pendiente
            // con su clave, nadie extiende nada, y lo mira una persona. Reintentar a
            // ciegas lo que no se sabe si se cobro es como se cobra dos veces.
            if (!cobro.Exito || cobro.Valor is null)
            {
                contadores.ParaRevisar++;
                continue;
            }

            // El mismo camino que el aviso de la pasarela. El rechazo deja el intento
            // Fallido y la suscripcion EXACTAMENTE como estaba (RN-S7-10).
            var resuelto = await ResolverAsync(cobro.Valor, ct);
            // Pendiente (22-nov-2026) cuenta como «para revisar»: el intento sigue Pendiente, no
            // se reintenta (ES-1) y no se avisa de un rechazo que no hubo.
            if (!resuelto.Exito || resuelto.Valor is null || resuelto.Valor.Pendiente)
                contadores.ParaRevisar++;
            else if (resuelto.Valor.Aprobado)
                contadores.Cobradas++;
            else
            {
                contadores.Rechazadas++;

                // ES-1. «Actualiza tu tarjeta», uno por periodo (la clave del aviso lo
                // garantiza aunque el reintento de manana tambien falle). Solo dentro de la
                // gracia: el cobro tardio ocurre despues del vencimiento, cuando ya no hay
                // plazo que ofrecer.
                if (!esCobroTardio)
                    await _suscripciones.AvisarCobroRechazadoAsync(
                        s.PerfilPrestadorId, s.Id, s.VigenteHasta, ct);
            }
        }
    }

    // ------------------------------------------------------------- Conciliar

    /// <summary>
    /// Cuanto se espera antes de preguntarle a la pasarela por un cobro automatico Pendiente.
    /// El cobro se resuelve en la misma llamada; si a la media hora sigue Pendiente, la
    /// respuesta se perdio o la pasarela todavia no decide.
    /// </summary>
    public static readonly TimeSpan EsperaAntesDeConciliar = TimeSpan.FromMinutes(30);

    /// <summary>Cuantos se consultan por corrida, para no colgarse de la pasarela si hay muchos.</summary>
    public const int TopeDeConciliacionPorCorrida = 50;

    public async Task<ResumenDeConciliacion> ConciliarCobrosAutomaticosAsync(CancellationToken ct = default)
    {
        var pendientes = await _repo.IntentosPendientesPorPrefijoAsync(
            PrefijoCobroAutomatico, _reloj.Ahora - EsperaAntesDeConciliar,
            TopeDeConciliacionPorCorrida, ct);

        int pagados = 0, rechazados = 0, sinResolver = 0;
        foreach (var intento in pendientes)
        {
            // Fuera de toda transaccion, como el cobro: una llamada de red con filas bloqueadas
            // las deja bloqueadas lo que tarde la pasarela.
            var consulta = await _pasarela.ConsultarCobroAsync(intento.Id, ct);

            // No se sabe (no contesta, no la conoce) o todavia no decide: sigue Pendiente. Sin
            // auditoria por corrida: seria una fila por hora por cobro sin decir nada nuevo.
            if (!consulta.Exito || consulta.Valor is null || consulta.Valor.Pendiente
                || consulta.Valor.IntentoDePagoId != intento.Id)
            {
                sinResolver++;
                continue;
            }

            _auditor.Registrar(Auditar.Entrada(
                "cobro_conciliado", "intentos_de_pago", intento.Id, _reloj.Ahora,
                contexto: new { veredicto = consulta.Valor.Veredicto.ToString(), pasarela = _pasarela.Nombre }));

            // El MISMO camino que el aviso y que el cobro automatico: monto, idempotencia y
            // vigencia se deciden alli y en ningun otro sitio.
            var resuelto = await ResolverAsync(consulta.Valor, ct);
            if (!resuelto.Exito || resuelto.Valor is null || resuelto.Valor.Pendiente)
            {
                sinResolver++;
                continue;
            }

            if (resuelto.Valor.Aprobado)
            {
                pagados++;
                continue;
            }

            rechazados++;

            // ES-1: el «actualiza tu tarjeta» que habria salido si el rechazo hubiera llegado a
            // tiempo. Solo dentro de la gracia (antes de vencer), igual que en el cobro; la clave
            // del aviso garantiza uno por periodo aunque ya hubiera salido.
            var s = await _repo.PorIdAsync(intento.SuscripcionId, ct);
            if (s is not null && _reloj.Ahora < s.VigenteHasta)
                await _suscripciones.AvisarCobroRechazadoAsync(
                    s.PerfilPrestadorId, s.Id, s.VigenteHasta, ct);
        }

        await _trabajo.GuardarAsync(ct);
        return new ResumenDeConciliacion(pendientes.Count, pagados, rechazados, sinResolver);
    }

    // ------------------------------------------------------------- Confirmar

    public async Task<Resultado<ConfirmacionDto>> ConfirmarAsync(
        AvisoDePasarela aviso, CancellationToken ct = default)
    {
        // Traducir y verificar el aviso es trabajo del adaptador: es el unico que sabe
        // como firma su pasarela. Si no lo puede leer, no se toca nada.
        var leido = await _pasarela.LeerConfirmacionAsync(aviso, ct);
        if (!leido.Exito || leido.Valor is null)
            return Resultado.Falla<ConfirmacionDto>(
                leido.Codigo ?? Fallas.Validacion,
                leido.Mensaje ?? "No se pudo leer la confirmación de la pasarela.");

        return await ResolverAsync(leido.Valor, ct);
    }

    /// <summary>
    /// Lo que se hace con un veredicto, venga del aviso de la pasarela (
    /// <see cref="ConfirmarAsync"/>) o del cobro automatico (
    /// <see cref="CobrarVencimientosAsync"/>).
    ///
    /// <para>
    /// Esta extraido para que esos dos caminos no se bifurquen: la idempotencia del
    /// intento, la comparacion del monto, el canje del cupon y la UNICA llamada a
    /// <see cref="IServicioSuscripciones.RegistrarPeriodoPagadoAsync"/> viven aqui y en
    /// ningun otro sitio. Dos copias de esta logica serian dos reglas de vigencia, y la
    /// segunda se enteraria tarde de cada arreglo de la primera.
    /// </para>
    /// </summary>
    private Task<Resultado<ConfirmacionDto>> ResolverAsync(
        CobroResuelto r, CancellationToken ct)
    {
        return _trabajo.EnTransaccionAsync(async t =>
        {
            // El bloqueo de fila. La segunda confirmacion del mismo cobro ESPERA aqui y,
            // cuando entra, lee el estado ya cambiado. Es lo mismo que hace CC-01 con el
            // bloque horario, y por la misma razon: comprobar y escribir sin bloqueo deja
            // una ventana en la que los dos creen ser el primero.
            var intento = await _repo.TomarIntentoAsync(r.IntentoDePagoId, t);
            if (intento is null)
                return Resultado.Falla<ConfirmacionDto>(
                    Fallas.NoEncontrado, "Ese cobro no existe.");

            // Aqui esta la idempotencia que importa: ya pagado, se devuelve lo mismo que
            // la primera vez y NO se vuelve a extender. La garantia ultima no es este
            // «if», es el indice unico ux_pago_intento: un intento, un pago como maximo.
            if (intento.Estado == EstadoIntentoPago.Pagado)
            {
                var s = await _repo.PorIdAsync(intento.SuscripcionId, t);
                return Resultado.Ok(new ConfirmacionDto(
                    intento.Id, Aprobado: true, intento.Estado.ToString(),
                    s?.VigenteHasta, "Este pago ya estaba registrado.", Nueva: false));
            }

            if (intento.Estado != EstadoIntentoPago.Pendiente)
            {
                // Un «pagado» sobre un intento ya cerrado como fallido no deberia pasar desde que
                // el pendiente no cierra, pero si pasa es plata cobrada sin mes: que quede a la
                // vista para revisarla a mano, no solo en el registro de la pasarela.
                if (r.Aprobado)
                {
                    _auditor.Registrar(Auditar.Entrada(
                        "cobro_pagado_sobre_intento_cerrado", "intentos_de_pago", intento.Id,
                        _reloj.Ahora, contexto: new { estado = intento.Estado.ToString(), monto = r.MontoConfirmado }));
                    await _trabajo.GuardarAsync(t);
                }
                return Resultado.Falla<ConfirmacionDto>(
                    Fallas.Conflicto,
                    $"Ese cobro ya se cerró como {intento.Estado.ToString().ToLowerInvariant()}. "
                    + "Empieza un pago nuevo.");
            }

            // La pasarela todavia no sabe (22-nov-2026): el intento NO se cierra. Antes esto caia
            // en el rechazo de abajo, el intento quedaba Fallido y el aviso de «pagada» que
            // llegaba despues encontraba «ya se cerró como fallido»: la persona pagaba y no
            // recibia su mes.
            if (r.Pendiente)
            {
                _auditor.Registrar(Auditar.Entrada(
                    "cobro_pendiente", "intentos_de_pago", intento.Id, _reloj.Ahora,
                    contexto: new { referencia = r.ReferenciaPasarela }));
                await _trabajo.GuardarAsync(t);
                return Resultado.Ok(new ConfirmacionDto(
                    intento.Id, Aprobado: false, intento.Estado.ToString(), null,
                    "Tu pago se está procesando. Cuando la pasarela lo confirme, tu suscripción se actualiza sola.",
                    Nueva: false, Pendiente: true));
            }

            if (!r.Aprobado)
            {
                intento.MarcarFallido(_reloj.Ahora, r.MotivoFallo);

                // Una inscripcion rechazada NO suelta el cupo (20-nov-2026): el cupo se tomo sin
                // tarjeta y es de la persona hasta que termine su mes gratis. Puede probar con
                // otra tarjeta; si el mes termina sin ninguna, lo libera el trabajo diario.

                _auditor.Registrar(Auditar.Entrada(
                    "cobro_rechazado", "intentos_de_pago", intento.Id, _reloj.Ahora,
                    contexto: new { motivo = r.MotivoFallo }));
                await _trabajo.GuardarAsync(t);

                // Exito del caso de uso, no del cobro: una tarjeta rechazada es un
                // desenlace normal y la pantalla tiene que poder contarlo con calma.
                return Resultado.Ok(new ConfirmacionDto(
                    intento.Id, Aprobado: false, intento.Estado.ToString(), null,
                    r.MotivoFallo ?? "El pago no se completó. Puedes intentarlo otra vez.",
                    Nueva: true));
            }

            // Lo que la pasarela dice que cobro, contra lo que guardamos antes de salir a
            // internet. No se extiende nada si no coinciden: un mes a mitad de precio por
            // un aviso manipulado es peor que un cobro que hay que revisar a mano.
            if (r.MontoConfirmado is { } confirmado && confirmado != intento.Monto)
            {
                _auditor.Registrar(Auditar.Entrada(
                    "cobro_monto_no_coincide", "intentos_de_pago", intento.Id, _reloj.Ahora,
                    contexto: new { esperado = intento.Monto, confirmado }));
                await _trabajo.GuardarAsync(t);
                return Resultado.Falla<ConfirmacionDto>(
                    Fallas.Conflicto,
                    "El monto confirmado no coincide con el del cobro. No se registró nada.");
            }

            // RN-S7-01 y «al cupo 50 se cierra» (decisión de Pablo, 12-nov): una inscripcion solo
            // hace fundador a quien tiene un cupo. Si la reserva vencio y el cupo lo tomo otra
            // persona, el aviso puede llegar igual (la persona inscribio la tarjeta tarde):
            // antes se ignoraba el resultado de confirmar y quedaba un fundador SIN cupo, y se
            // podian pasar de 50 (defecto 1 del informe JQ-7). Se mira ANTES de marcar pagado.
            //
            // Si todavia queda un cupo libre, se le da ese (decisión de Pablo, 20-nov): rechazar
            // a alguien que ya inscribio su tarjeta mientras sobran cupos no protege nada. Solo
            // con los 50 tomados se le dice que no alcanzo.
            if (intento.Tipo == TipoDeIntento.Inscripcion)
            {
                var cupo = await _suscripciones.ConfirmarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                if (!cupo.Exito)
                {
                    var otro = await _suscripciones.ReservarCupoFundadorAsync(intento.PerfilPrestadorId, ct: t);
                    if (otro.Exito)
                        cupo = await _suscripciones.ConfirmarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                }
                if (!cupo.Exito)
                {
                    const string sinCupo =
                        "El cupo que habías reservado venció y mientras tanto se tomaron todos los del plan fundador.";
                    intento.MarcarFallido(_reloj.Ahora, sinCupo);
                    _auditor.Registrar(Auditar.Entrada(
                        "inscripcion_sin_cupo", "intentos_de_pago", intento.Id, _reloj.Ahora,
                        contexto: new { perfil = intento.PerfilPrestadorId }));
                    await _trabajo.GuardarAsync(t);

                    // Exito del caso de uso y no del cupo, igual que un rechazo de la tarjeta:
                    // la pasarela no tiene que reintentar, y la pantalla lo cuenta con calma.
                    return Resultado.Ok(new ConfirmacionDto(
                        intento.Id, Aprobado: false, intento.Estado.ToString(), null,
                        sinCupo + " No se cobró nada.", Nueva: true));
                }
            }

            if (r.ReferenciaPasarela is not null) intento.ReferenciaPasarela = r.ReferenciaPasarela;

            // RN-S7-01: una INSCRIPCION no extiende un mes pagado ni crea fila de pago,
            // porque no se cobro nada. Lo que hace es dejar el cupo definitivo (ya hecho
            // arriba) y arrancar el mes gratis.
            if (intento.Tipo == TipoDeIntento.Inscripcion)
            {
                // Antes de marcar el intento como pagado: si la regla del mes gratis lo rechaza
                // (quien ya pago otro plan), el intento tiene que poder quedar fallido.
                var cambio = await _suscripciones.PasarAFundadorConMesGratisAsync(
                    intento.SuscripcionId, intento.ReferenciaPasarela, t);
                if (!cambio.Exito)
                {
                    // Igual que «inscripcion_sin_cupo»: el cupo (que se confirmo unas lineas
                    // antes) se suelta, el intento queda fallido con su motivo y la pantalla lo
                    // cuenta con calma. Exito del caso de uso, para que la pasarela no reintente.
                    await _suscripciones.LiberarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                    var motivo = cambio.Mensaje ?? "No se pudo confirmar la inscripción.";
                    intento.MarcarFallido(_reloj.Ahora, motivo);
                    _auditor.Registrar(Auditar.Entrada(
                        "inscripcion_rechazada_mes_gratis", "intentos_de_pago", intento.Id,
                        _reloj.Ahora, contexto: new { perfil = intento.PerfilPrestadorId }));
                    await _trabajo.GuardarAsync(t);

                    return Resultado.Ok(new ConfirmacionDto(
                        intento.Id, Aprobado: false, intento.Estado.ToString(), null,
                        motivo + " No se cobró nada.", Nueva: true));
                }

                intento.MarcarPagado(_reloj.Ahora);

                _auditor.Registrar(Auditar.Entrada(
                    "inscripcion_fundador_confirmada", "intentos_de_pago", intento.Id,
                    _reloj.Ahora, contexto: new { vigenteHasta = cambio.Valor }));

                await _trabajo.GuardarAsync(t);

                return Resultado.Ok(new ConfirmacionDto(
                    intento.Id, Aprobado: true, intento.Estado.ToString(), cambio.Valor,
                    "Tu cupo de fundador quedó confirmado y tus 3 meses gratis empezaron a correr.",
                    Nueva: true));
            }

            intento.MarcarPagado(_reloj.Ahora);

            // El llamador que faltaba. Toda la regla de vigencia sigue viviendo alli y no
            // aqui: quien paga el dia 25 de un mes de 30 no pierde los 5 que le quedaban.
            //
            // La decision de si extender desde el vencimiento original sale del INTENTO:
            // si es un cobro automatico (ClaveIdempotencia empieza con el prefijo),
            // se extiende desde el VigenteHasta de la suscripcion TAL COMO ESTA.
            // VencerExpiradasAsync solo cambia Estado, no VigenteHasta.
            // Si no es cobro automatico (pago manual), se queda la logica de siempre
            // (desde hoy si ya vencio).
            var esCobroAutomatico = intento.ClaveIdempotencia?.StartsWith(PrefijoCobroAutomatico) == true;

            // El plan que se PAGO es el que queda (22-nov-2026). Antes la suscripcion se quedaba
            // con el plan que tenia: quien pagaba Profesional seguia en «prueba» y no recibia lo
            // que pago, y el cobro automatico (que lee el plan de la suscripcion) no le cobraba.
            //
            // El plan fundador solo con cupo: el cupo se reservo al empezar a pagar, y aqui se
            // deja definitivo. Si la reserva vencio y se la llevo otro, se prueba con un cupo
            // libre (igual que la inscripcion); sin ninguno, la persona YA pago y el mes se
            // acredita igual, pero en el plan mensual (Esencial): nunca un pago sin acreditar, y
            // nunca un fundador numero 51. Queda auditado para revisarlo a mano.
            var plan = await _repo.PlanPorIdAsync(intento.PlanId, t);
            var planQueQueda = plan?.Id;
            if (plan?.Codigo == ServicioSuscripciones.PlanFundador)
            {
                var cupo = await _suscripciones.ConfirmarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                if (!cupo.Exito
                    && (await _suscripciones.ReservarCupoFundadorAsync(intento.PerfilPrestadorId, ct: t)).Exito)
                    cupo = await _suscripciones.ConfirmarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                if (!cupo.Exito)
                {
                    planQueQueda = (await _repo.PlanPorCodigoAsync(ServicioSuscripciones.PlanMensual, t))?.Id;
                    _auditor.Registrar(Auditar.Entrada(
                        "cobro_fundador_sin_cupo", "intentos_de_pago", intento.Id, _reloj.Ahora,
                        contexto: new { monto = intento.Monto, planQueQueda }));
                }
            }

            var pagado = await _suscripciones.RegistrarPeriodoPagadoAsync(
                intento.SuscripcionId, intento.Meses, intento.Monto,
                intento.ReferenciaPasarela, intento.Id, esCobroAutomatico, planQueQueda, t);
            if (!pagado.Exito)
                return Resultado.Falla<ConfirmacionDto>(pagado.Codigo!, pagado.Mensaje!);

            // El canje nace con el pago y no antes: si naciera al crear el intento, una
            // tarjeta rechazada le quemaria el cupon a quien no llego a pagar nada.
            //
            // Y si YA hay canje (dos intentos con el mismo cupon, pagados los dos), el mes se
            // acredita igual —la persona pago ese monto— y no se crea un segundo canje: hasta el
            // 22-nov-2026 el INSERT chocaba con ux_canje_cupon_perfil, la transaccion entera se
            // deshacia con un 500 y el pago quedaba sin acreditar.
            var yaCanjeado = intento.CodigoCupon is not null
                             && await _repo.YaCanjeoCuponAsync(intento.PerfilPrestadorId, t);
            if (yaCanjeado)
                _auditor.Registrar(Auditar.Entrada(
                    "cupon_ya_canjeado_pago_acreditado", "intentos_de_pago", intento.Id, _reloj.Ahora,
                    contexto: new { cupon = intento.CodigoCupon, descuento = intento.MontoDescuento }));
            else if (intento.CodigoCupon is { } codigoCupon)
                _repo.AgregarCanje(new CanjeDeCupon
                {
                    CodigoCupon = codigoCupon,
                    PerfilPrestadorId = intento.PerfilPrestadorId,
                    PagoId = pagado.Valor,
                    MontoDescontado = intento.MontoDescuento,
                    CanjeadoEn = _reloj.Ahora,
                });

            _auditor.Registrar(Auditar.Entrada(
                "cobro_confirmado", "intentos_de_pago", intento.Id, _reloj.Ahora,
                contexto: new { monto = intento.Monto, cupon = intento.CodigoCupon }));

            await _trabajo.GuardarAsync(t);

            var suscripcion = await _repo.PorIdAsync(intento.SuscripcionId, t);
            return Resultado.Ok(new ConfirmacionDto(
                intento.Id, Aprobado: true, intento.Estado.ToString(),
                suscripcion?.VigenteHasta,
                "Pago registrado. Tu suscripción quedó vigente un mes más.", Nueva: true));
        }, ct);
    }
}
