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
/// TBL-28. Solo lectura para administradores (API-61).
/// Paginacion por cursor (fecha + id), orden mas nuevo primero.
/// </summary>
public interface IRepositorioAuditoria
{
    /// <summary>
    /// Filtra por entidad+entidadId o por actorId (exactamente uno de los dos).
    /// Devuelve una fila mas para detectar si hay pagina siguiente.
    /// </summary>
    Task<IReadOnlyList<RegistroAuditoria>> ConsultarAsync(
        string? entidad, Guid? entidadId, Guid? actorId,
        DateTime? antesDe, long? antesDeId, int limite, CancellationToken ct = default);

    /// <summary>
    /// Cuenta intentos fallidos de activacion para una tarjeta en una ventana de tiempo.
    /// Usado para implementar el bloqueo 4B.5: 5 fallos en 15 minutos -> bloqueo 1 hora.
    /// La consulta debe ejecutarse dentro de la misma transaccion que tiene la tarjeta bloqueada (FOR UPDATE).
    /// </summary>
    Task<int> ContarActivacionesFallidasAsync(
        Guid tarjetaId, DateTime desde, DateTime hasta, CancellationToken ct = default);

    /// <summary>
    /// Trae solo las fechas (OcurridoEn) de los intentos fallidos de activacion de una tarjeta
    /// entre dos instantes, con filtro en SQL y ordenadas por fecha.
    /// Usado para verificar la ventana de 15 minutos del bloqueo 4B.5 sin traer todo el registro.
    /// </summary>
    Task<IReadOnlyList<DateTime>> ObtenerFechasDeFallosAsync(
        Guid tarjetaId, DateTime desde, DateTime hasta, CancellationToken ct = default);
}
