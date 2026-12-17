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
/// MOD-05. La consulta de CU-08, que es la mas caliente del producto.
///
/// Devuelve <see cref="FilaDeBusqueda"/> y no entidades del dominio a proposito: una
/// busqueda no necesita perfiles completos, y traerlos obligaria a cargar la direccion
/// cifrada y la ubicacion exacta solo para despues descartarlas. Lo que no se trae no se
/// puede filtrar por accidente (RN-S3-02).
/// </summary>
public interface IRepositorioBusqueda
{
    /// <summary>
    /// Por tramo de distancia. El punto ya viene resuelto a zona por MOD-04, porque la
    /// cobertura de la zona es un filtro duro del paso 5 de CU-08.
    ///
    /// <b>El orden es (tramo, verificado, reputacion publica, resenas, id).</b> Se ordena
    /// por el TRAMO —el kilometro entero que la pantalla muestra— y no por los metros
    /// exactos, por dos razones: (1) hoy todos los prestadores de una zona estan a la
    /// misma distancia exacta, la de su centroide, asi que sin desempate el orden seria
    /// el de un UUID; (2) ordenar por la distancia exacta filtra mas que la redondeada:
    /// dos prestadores de "a 3 km" que cambian de orden segun desde donde se busca
    /// delatan de que lado de una linea estan.
    ///
    /// El cursor es keyset sobre esa misma tupla: nada de OFFSET.
    /// </summary>
    Task<IReadOnlyList<FilaDeBusqueda>> PorDistanciaAsync(
        CriteriosDeConsulta criterios, double latitud, double longitud, int radioMetros,
        PosicionDeBusqueda? desde, CancellationToken ct = default);

    /// <summary>
    /// Sin punto: filtra por zona y ordena por (verificado, reputacion publica, resenas,
    /// id). Es el camino normal mientras N-08 no exista (RN-S3-07 y flujo 4C.4 de CU-08).
    /// </summary>
    Task<IReadOnlyList<FilaDeBusqueda>> PorZonaAsync(
        CriteriosDeConsulta criterios, PosicionDeBusqueda? desde,
        CancellationToken ct = default);

    /// <summary>
    /// API-62. Cuanta gente hay y quien se sumo recien, con EL MISMO criterio de "visible" que la
    /// busqueda: publicado y con suscripcion vigente (RN-S3-01 y RN-S3-09). Si la portada
    /// contara a quien la busqueda no muestra, diria "14 personas en el Centro" y al entrar
    /// aparecerian 12.
    /// </summary>
    Task<ResumenCrudo> ResumenAsync(
        DateTime ahora, int recientes, CancellationToken ct = default);

    /// <summary>
    /// API-63. La barra de busqueda: texto libre, ordenado como pida la persona. Mismo criterio
    /// de "visible" que la busqueda por rubro (publicado y con suscripcion vigente).
    /// </summary>
    Task<IReadOnlyList<FilaDeTexto>> PorTextoAsync(
        CriteriosDeTexto criterios, CancellationToken ct = default);

    /// <summary>
    /// CS-08. Las tarjetas de esos perfiles, solo de los PUBLICADOS y en cualquier orden (el
    /// servicio las ordena). El promedio sale tal cual esta guardado: RN-S5-11 la aplica el servicio.
    /// </summary>
    Task<IReadOnlyList<TarjetaFila>> TarjetasPorIdAsync(
        IReadOnlyList<Guid> perfilIds, DateOnly hoy, CancellationToken ct = default);
}
