using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>
/// MOD-13. Lo que el modulo de suscripciones necesita de la base.
///
/// VigentesEntreAsync esta aparte de VigenteDePrestadorAsync a proposito: la busqueda
/// no puede preguntar prestador por prestador, y si el puerto no ofreciera la version
/// en lote, quien lo implemente acabaria haciendo el bucle igual.
/// </summary>
public interface IRepositorioSuscripciones
{
    Task<Suscripcion?> PorIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>La vigente de ese prestador, o nulo. Vigente = (Prueba|Activa) y fecha futura.</summary>
    Task<Suscripcion?> VigenteDePrestadorAsync(
        Guid perfilPrestadorId, DateTime ahora, CancellationToken ct = default);

    /// <summary>La ultima que tuvo, vigente o no. Para el panel del prestador.</summary>
    Task<Suscripcion?> UltimaDePrestadorAsync(
        Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>De los identificadores dados, cuales estan vigentes. UNA consulta.</summary>
    Task<IReadOnlyCollection<Guid>> VigentesEntreAsync(
        IReadOnlyCollection<Guid> perfilPrestadorIds, DateTime ahora,
        CancellationToken ct = default);

    /// <summary>Pasadas de fecha pero todavia marcadas Prueba o Activa.</summary>
    Task<IReadOnlyList<Suscripcion>> ExpiradasSinMarcarAsync(
        DateTime ahora, CancellationToken ct = default);

    /// <summary>
    /// Suscripciones activas que vencieron en la ventana [desde, ahora].
    /// Se usa para el cobro tardio: si el trabajo diario no corrio y una suscripcion
    /// vencio mientras tanto (dentro de los ultimos 7 dias), se cobra al despertar.
    /// </summary>
    Task<IReadOnlyList<Suscripcion>> ActivasVencidasDesdeAsync(
        DateTime desde, DateTime ahora, CancellationToken ct = default);

    /// <summary>Vigentes que vencen antes de una fecha, para avisar con tiempo.</summary>
    Task<IReadOnlyList<Suscripcion>> VigentesQueVencenAntesDeAsync(
        DateTime ahora, DateTime hasta, CancellationToken ct = default);

    Task<Plan?> PlanPorCodigoAsync(string codigo, CancellationToken ct = default);

    /// <summary>El plan de un intento de pago, activo o no: lo que se compro, se compro.</summary>
    Task<Plan?> PlanPorIdAsync(short id, CancellationToken ct = default);

    Task<IReadOnlyList<Plan>> PlanesActivosAsync(CancellationToken ct = default);

    /// <summary>Comprueba el perfil sin traerlo entero ni depender del repositorio de MOD-01.</summary>
    Task<bool> ExistePerfilPrestadorAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>
    /// El correo del usuario de ese perfil prestador, o nulo si el perfil no existe.
    /// Se usa para enviar el correo a Flow.cl al iniciar un cobro o una inscripcion.
    /// </summary>
    Task<string?> CorreoDelUsuarioDePerfilAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>
    /// A quien pertenece cada perfil, para poder avisarle. UNA consulta, por el mismo motivo
    /// que <see cref="VigentesEntreAsync"/>: el trabajo diario puede tener cientos de
    /// suscripciones por vencer y preguntar una por una serian cientos de idas a la base.
    ///
    /// Los perfiles que no existan simplemente no aparecen en el resultado.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, Guid>> UsuariosDePerfilesAsync(
        IReadOnlyCollection<Guid> perfilPrestadorIds, CancellationToken ct = default);

    void Agregar(Suscripcion suscripcion);
    void AgregarPago(Pago pago);

    /// <summary>Cuantos de los 50 cupos fundador estan libres o con reserva expirada.</summary>
    Task<int> CuposFundadorDisponiblesAsync(DateTime ahora, CancellationToken ct = default);

    /// <summary>
    /// Cuantos cupos hay sembrados en total. Se CUENTAN, no se declaran: una prueba que
    /// comparase el total contra la misma constante que lo define no vigilaria nada.
    /// </summary>
    Task<int> CuposFundadorTotalesAsync(CancellationToken ct = default);

    /// <summary>
    /// Reserva atomicamente uno de los 50 cupos fundador hasta <paramref name="hasta"/>.
    /// Idempotente si <paramref name="perfilPrestadorId"/> ya tiene uno asignado.
    /// Devuelve el numero (1..50), o null si los 50 estan ocupados.
    /// </summary>
    Task<short?> IntentarReservarCupoFundadorAsync(
        Guid perfilPrestadorId, DateTime ahora, DateTime hasta, CancellationToken ct = default);

    /// <summary>
    /// El cupo que tiene ese perfil, reservado o confirmado, o nulo. Sin esto, quien ya es
    /// fundador dejaria de poder pagar su mensualidad al precio congelado el dia que se
    /// tomara el cupo 50: la descripcion del plan promete «mientras mantengas tu
    /// suscripcion activa», y eso solo se puede cumplir si se distingue «no hay cupos»
    /// de «este ya tiene el suyo».
    /// </summary>
    Task<short?> CupoFundadorDeAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>
    /// N3. El cupo de ese perfil con su plazo: <c>ReservadoHasta</c> nulo = confirmado. Nulo si
    /// no tiene. Hace falta para distinguir «reservado y vigente» de «reserva vencida»: desde el
    /// 22-nov-2026 la tarjeta solo se inscribe sobre una reserva vigente, y una vencida obliga a
    /// volver a tomar el cupo (con captcha).
    /// </summary>
    Task<EstadoCupoFundador?> EstadoCupoFundadorDeAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>Deja el cupo de ese perfil sin fecha de vencimiento. False si no tenia cupo.</summary>
    Task<bool> ConfirmarCupoFundadorAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>Libera el cupo ocupado o reservado por ese perfil. False si no tenia cupo.</summary>
    Task<bool> LiberarCupoFundadorAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>Suelta reservas temporales expiradas (reservado_hasta &lt;= ahora).</summary>
    Task<int> LiberarReservasFundadorVencidasAsync(DateTime ahora, CancellationToken ct = default);

    // ------------------------------------------------------------ TBL-36 el cobro

    Task<IntentoDePago?> IntentoPorIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// CC-04. El intento que ya creo esa clave, si existe Y es de ese perfil. El doble envio
    /// del mismo formulario tiene que devolver el MISMO intento y no crear un segundo cobro.
    ///
    /// Filtra por dueno a proposito: la clave la inventa el cliente, y buscarla en toda la
    /// tabla le entregaria el intento AJENO (con su UrlParaPagar) a quien presentara una clave
    /// que ya uso otro prestador. Que exista pero sea de otro lo dice
    /// <see cref="ClaveDeIntentoUsadaAsync"/>.
    /// </summary>
    Task<IntentoDePago?> IntentoPorClaveAsync(
        string clave, Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>
    /// Si algun intento, de quien sea, ya usa esa clave. Solo un si o un no: lo usan el
    /// conflicto controlado de API-68/API-76 y el cobro automatico, cuya clave la arma el
    /// servidor y basta con saber que ya existe.
    /// </summary>
    Task<bool> ClaveDeIntentoUsadaAsync(string clave, CancellationToken ct = default);

    /// <summary>
    /// RN-S7-08. Si ese perfil tiene un intento de COBRO con cupon, todavia Pendiente, creado
    /// despues de <paramref name="desde"/>. Evita abrir un segundo intento con el mismo cupon.
    /// </summary>
    Task<bool> HayIntentoConCuponPendienteAsync(
        Guid perfilPrestadorId, DateTime desde, CancellationToken ct = default);

    /// <summary>
    /// El estado de la CUENTA duena de ese perfil, o nulo si el perfil no existe. Lo usa el
    /// cobro automatico: a una cuenta eliminada o suspendida no se le cobra.
    /// </summary>
    Task<EstadoCuenta?> EstadoDeCuentaDePerfilAsync(
        Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>
    /// ES-1. Todos los intentos cuya clave empieza por <paramref name="prefijo"/>: el cobro
    /// automatico de un periodo y sus reintentos diarios comparten el prefijo
    /// <c>cobro-automatico:{suscripcion}:{periodo}</c>, y la gracia se decide mirandolos juntos.
    /// </summary>
    Task<IReadOnlyList<IntentoDePago>> IntentosPorPrefijoDeClaveAsync(
        string prefijo, CancellationToken ct = default);

    /// <summary>
    /// Conciliacion (25-nov-2026): los intentos Pendientes cuya clave empieza por
    /// <paramref name="prefijo"/> y que nacieron antes de <paramref name="creadosAntesDe"/>, los
    /// mas viejos primero y a lo mas <paramref name="tope"/>.
    /// </summary>
    Task<IReadOnlyList<IntentoDePago>> IntentosPendientesPorPrefijoAsync(
        string prefijo, DateTime creadosAntesDe, int tope, CancellationToken ct = default);

    /// <summary>
    /// <c>SELECT ... FOR UPDATE</c> sobre la fila del intento, igual que
    /// <see cref="IRepositorioAgenda.TomarBloqueAsync"/>. La segunda confirmacion de la
    /// MISMA pasarela espera aqui y, cuando entra, lee el estado ya cambiado.
    ///
    /// Solo sirve dentro de <see cref="IUnidadDeTrabajo.EnTransaccionAsync{T}"/>: fuera de
    /// una transaccion el bloqueo se suelta al terminar la consulta y no protege nada.
    /// </summary>
    Task<IntentoDePago?> TomarIntentoAsync(Guid id, CancellationToken ct = default);

    void AgregarIntento(IntentoDePago intento);

    /// <summary>
    /// Si este perfil ya tuvo algun mes pagado. Es lo que distingue «el primer mes que se
    /// paga» del segundo, y de eso depende el cupon: el primer mes de vida de la cuenta es
    /// la prueba gratuita, asi que el descuento cae sobre el primer PAGO, no sobre el
    /// primer mes.
    /// </summary>
    Task<bool> TuvoMesPagadoAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    // ------------------------------------------------------------ TBL-34/35 el cupon

    /// <summary>El cupon tal como esta guardado, sirva o no: quien decide es el servicio.</summary>
    Task<Cupon?> CuponPorCodigoAsync(string codigo, CancellationToken ct = default);

    /// <summary>
    /// Si esta cuenta ya canjeo un cupon. Uno por cuenta y para siempre; el indice unico
    /// ux_canje_cupon_perfil es la garantia de la base, esto solo evita llegar hasta el.
    /// </summary>
    Task<bool> YaCanjeoCuponAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    void AgregarCanje(CanjeDeCupon canje);
}
