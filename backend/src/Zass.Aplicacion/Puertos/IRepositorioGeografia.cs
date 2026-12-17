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
/// MOD-04. TBL-10 zona y TBL-11 cobertura_prestador.
///
/// Las zonas se traen TODAS y la mas cercana se elige en memoria. Es deliberado: hoy son
/// decenas, caben en una consulta, y asi la regla vive en el dominio y se prueba sin base
/// de datos. Cuando pasen de unos cientos habra que mover esto a PostGIS con una columna
/// geography y un indice GIST, y se notara en esta firma, no en todo el modulo.
/// </summary>
public interface IRepositorioGeografia
{
    Task<IReadOnlyList<Zona>> ZonasAsync(string? sector = null, CancellationToken ct = default);

    Task<Zona?> ZonaPorIdAsync(int zonaId, CancellationToken ct = default);

    /// <summary>Las zonas pedidas, en UNA consulta, para validar una lista de cobertura.</summary>
    Task<IReadOnlyList<Zona>> ZonasPorIdsAsync(
        IReadOnlyCollection<int> ids, CancellationToken ct = default);

    Task<IReadOnlyList<CoberturaPrestador>> CoberturaDePrestadorAsync(
        Guid perfilPrestadorId, CancellationToken ct = default);

    void AgregarCobertura(CoberturaPrestador cobertura);
    void QuitarCobertura(CoberturaPrestador cobertura);
}
