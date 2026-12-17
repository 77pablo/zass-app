using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Suscripciones;

public sealed partial class ServicioCobros : IServicioCobros
{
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
}
