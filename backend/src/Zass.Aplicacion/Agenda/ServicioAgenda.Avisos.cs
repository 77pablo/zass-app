using Zass.Aplicacion.Catalogo;
using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Puertos;
using Zass.Aplicacion.Suscripciones;
using Zass.Dominio.Agenda;
using Zass.Dominio.Comun;
using Zass.Dominio.Reputacion;

namespace Zass.Aplicacion.Agenda;

public sealed partial class ServicioAgenda : IServicioAgenda
{
    // ------------------------------------------------------------- JQ-1: avisos de cita

    /// <summary>
    /// Claves deterministas (CC-04): una por cita, por tipo y —cuando el mismo tipo va a las dos
    /// partes— por rol. El índice único de TBL-27 es la última barrera; la primera es que cada
    /// transición solo ocurre una vez (Confirmar desde «solicitada», Cancelar devuelve lo mismo
    /// si ya está cancelada, Reprogramar responde por su propia clave).
    /// </summary>
    private static string ClaveConfirmada(Cita cita, string rol) => $"cita-confirmada:{cita.Id}:{rol}";

    private void AvisarRechazada(Cita cita, DateTime ahora) =>
        AvisarAlBuscador(cita, TipoNotificacion.CitaRechazada,
            "Tu solicitud de hora no se confirmó", $"cita-rechazada:{cita.Id}", ahora);

    private void AvisarAlBuscador(Cita cita, TipoNotificacion tipo, string asunto, string clave, DateTime ahora) =>
        Avisar(cita.Id, cita.BuscadorId, AvisosDeCita.RolBuscador, tipo, asunto, clave, ahora);

    private void AvisarAlPrestador(Cita cita, TipoNotificacion tipo, string asunto, string clave, DateTime ahora) =>
        Avisar(cita.Id, UsuarioDelPrestador(cita), AvisosDeCita.RolPrestador, tipo, asunto, clave, ahora);

    /// <summary>
    /// Sin perfil enlazado no hay a quién avisar. Se falla fuerte en vez de saltarse el aviso:
    /// un aviso que no se encola en silencio es justo el defecto que JQ-1 viene a cerrar.
    /// </summary>
    private static Guid UsuarioDelPrestador(Cita cita) =>
        cita.PerfilPrestador?.UsuarioId
        ?? throw new InvalidOperationException(
            "La cita llegó sin su perfil de prestador: el aviso no tendría destinatario.");

    /// <summary>
    /// La carga solo dice a quién va (el rol): ni fecha, ni hora, ni servicio, ni la otra
    /// persona. El texto lo arma la plantilla.
    /// </summary>
    private void Avisar(Guid citaId, Guid destinatarioId, string rol,
        TipoNotificacion tipo, string asunto, string clave, DateTime ahora) =>
        _avisos.Encolar(new Notificacion
        {
            DestinatarioId = destinatarioId,
            CitaId = citaId,
            Tipo = tipo,
            ClaveIdempotencia = clave,
            Asunto = asunto,
            Cuerpo = CargaDeAviso.ConCampos((AvisosDeCita.CampoRol, rol)),
            ProgramadaPara = ahora,
        });
}
