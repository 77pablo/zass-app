using Zass.Infraestructura.Datos.Repositorios;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// Candados de los valores de producto de la busqueda tolerante (pg_trgm). Derivar el esperado
/// de la misma constante que se vigila no la vigila: estos literales obligan a que mover el
/// umbral o el largo minimo rompa una prueba y haya que leer el porque antes de cambiarlo.
/// </summary>
public class CandadosBusquedaTolerante
{
    [Fact]
    public void El_umbral_de_similitud_del_catalogo_es_0_30()
        => Assert.Equal(0.30, RepositorioCatalogoEfCore.UmbralSimilitud);

    [Fact]
    public void El_largo_minimo_para_activar_el_fuzzy_es_3()
        => Assert.Equal(3, RepositorioCatalogoEfCore.LargoMinimoFuzzy);
}
