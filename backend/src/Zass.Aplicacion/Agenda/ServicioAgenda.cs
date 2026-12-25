using Zass.Aplicacion.Catalogo;
using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Puertos;
using Zass.Aplicacion.Suscripciones;
using Zass.Dominio.Agenda;
using Zass.Dominio.Comun;
using Zass.Dominio.Reputacion;

namespace Zass.Aplicacion.Agenda;

/// <summary>
/// MOD-06 · S4. La implementación.
///
/// Habla con MOD-03 y MOD-01 por sus **servicios**, nunca por sus repositorios: la duración y
/// el modo salen de <c>IServicioCatalogo.DatosDePrestadorServicioAsync</c> y el estado del
/// perfil de <c>IServicioIdentidad</c>. MOD-13 entra porque un prestador sin suscripción
/// vigente desaparece de la búsqueda (RN-S3-09) y por tanto tampoco da horas.
/// </summary>
public sealed partial class ServicioAgenda : IServicioAgenda
{
    /// <summary>RN-S4-02. No se agenda en el pasado ni con menos de 2 horas.</summary>
    public const double AnticipacionMinimaHoras = 2;

    /// <summary>Los bloques se generan con 8 semanas de anticipación (S4, sección 4).</summary>
    public const int SemanasDeVentana = 8;

    /// <summary>RN-S4-06. Más de esto con el mismo prestador es señal de otra cosa.</summary>
    public const int MaximoCitasActivasPorPrestador = 3;

    /// <summary>RN-S4-03. Una cita manual sin respuesta expira y libera el bloque.</summary>
    public static readonly TimeSpan PlazoDeRespuestaManual = TimeSpan.FromHours(24);

    /// <summary>T11. Si el prestador no marca asistencia en este plazo, se asume realizada.</summary>
    public static readonly TimeSpan PlazoParaMarcarAsistencia = TimeSpan.FromHours(72);

    /// <summary>
    /// Tope por pasada. Si hay más, la siguiente (en 15 min) sigue: mejor una pasada corta
    /// que una transacción larga o una reserva del planificador que venza a mitad.
    /// </summary>
    public const int MaximoPorPasada = 200;

    public const int LargoMaximoNota = 500;
    public const int LargoMaximoMotivo = 300;

    /// <summary>
    /// CC-06. Si una reprogramación espera más que esto por un bloqueo, falla rápido con un
    /// mensaje claro en vez de dejar a alguien mirando una pantalla que no responde.
    /// </summary>
    public static readonly TimeSpan EsperaDeBloqueo = TimeSpan.FromSeconds(3);

    private readonly IRepositorioAgenda _repo;
    private readonly IUnidadDeTrabajo _trabajo;
    private readonly IRelojSistema _reloj;
    private readonly IAuditor _auditor;
    private readonly IContactos _contactos;
    private readonly IServicioCatalogo _catalogo;
    private readonly IServicioIdentidad _identidad;
    private readonly IServicioSuscripciones _suscripciones;
    private readonly INotificaciones _avisos;

    public ServicioAgenda(
        IRepositorioAgenda repo, IUnidadDeTrabajo trabajo, IRelojSistema reloj,
        IAuditor auditor, IContactos contactos, IServicioCatalogo catalogo,
        IServicioIdentidad identidad, IServicioSuscripciones suscripciones,
        INotificaciones avisos)
    {
        _avisos = avisos;
        _repo = repo;
        _trabajo = trabajo;
        _reloj = reloj;
        _auditor = auditor;
        _contactos = contactos;
        _catalogo = catalogo;
        _identidad = identidad;
        _suscripciones = suscripciones;
    }

    // Cada caso de uso vive en ServicioAgenda.<Seccion>.cs (partial). Aqui quedan los
    // campos, el constructor y la traduccion de errores.

    // ------------------------------------------------------------- traducción

    private static CitaDto ADto(Cita c, bool nueva, string? servicio = null) => new(
        c.Id,
        c.Codigo,
        c.Estado.ToString(),
        c.Modo.ToString(),
        c.BloqueHorario?.InicioEn ?? default,
        c.BloqueHorario?.FinEn ?? default,
        servicio ?? c.PrestadorServicio?.Servicio?.Nombre ?? "",
        c.PrestadorServicioId,
        c.PerfilPrestadorId,
        c.PerfilPrestador?.NombrePublico ?? "",
        c.PerfilPrestador?.Slug ?? "",
        c.NotaBuscador,
        c.ExpiraEn,
        nueva,
        c.QuienFalto.ToString(),
        ReportarHasta(c),
        c is { Estado: EstadoCita.NoAsistio, QuienFalto: FaltaEnCita.Prestador }
            ? c.AcusadaEn + Cita.PlazoParaResponder : null);

    /// <summary>
    /// Mientras nadie confirme ni reporte, o cuando el prestador dijo que faltó el cliente: ahí
    /// el buscador todavía tiene su versión que dar.
    /// </summary>
    private static DateTime? ReportarHasta(Cita c)
    {
        var puede = c.Estado is EstadoCita.PendienteAsistencia
            || (c.Estado is EstadoCita.Realizada && !c.ServicioConfirmado)
            || c is { Estado: EstadoCita.NoAsistio, QuienFalto: FaltaEnCita.Cliente };
        return puede ? c.BloqueHorario?.FinEn + Cita.VentanaParaAcusar : null;
    }
}
