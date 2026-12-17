using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>MOD-12 · TBL-25/26. CS-18 y API-56 a API-58; API-55 y API-59 agregaran lo suyo.</summary>
public interface IRepositorioTarjetas
{
    /// <summary>La tarjeta con su perfil, o nulo. Comparacion exacta: el servicio ya normalizo.</summary>
    Task<Tarjeta?> PorUrlEstableAsync(string urlEstable, CancellationToken ct = default);

    /// <summary>
    /// API-55. Toma la fila de la tarjeta CON BLOQUEO (SELECT ... FOR UPDATE) para activacion.
    /// Incluye el perfil. Nulo si no existe o no esta en estado Emitida.
    /// </summary>
    Task<Tarjeta?> TomarParaActivarAsync(string urlEstable, CancellationToken ct = default);

    /// <summary>
    /// Comprueba si existe una tarjeta con esa URL estable (cualquier estado).
    /// Usado para distinguir "no existe" de "ya activada/vencida" sin revelar cual.
    /// </summary>
    Task<bool> ExistePorUrlEstableAsync(string urlEstable, CancellationToken ct = default);

    /// <summary>Sin identidad del visitante (R-20): la entidad no tiene donde guardarla.</summary>
    void AgregarEscaneo(EscaneoTarjeta escaneo);

    /// <summary>API-56. Las del perfil, sin seguimiento, la mas reciente primero.</summary>
    Task<IReadOnlyList<Tarjeta>> DePrestadorAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>
    /// API-57 y API-58. RASTREADA y por id, SIN filtrar por dueno: esa comprobacion vive en el
    /// servicio, donde la prueba unitaria la ve. Nulo si no existe.
    /// </summary>
    Task<Tarjeta?> PorIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// API-58. Una sola consulta agrupada por medio. Un escaneo cuenta en un periodo si
    /// <c>ocurrido_en >= desde</c>: el borde exacto entra.
    /// </summary>
    Task<EscaneosContados> EscaneosPorMedioAsync(
        Guid tarjetaId, DateTime desde7, DateTime desde30, CancellationToken ct = default);

    /// <summary>API-59. Agrega una tarjeta nueva en estado Emitida.</summary>
    void Agregar(Tarjeta tarjeta);
}
