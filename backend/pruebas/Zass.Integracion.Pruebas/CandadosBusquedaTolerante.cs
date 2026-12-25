using System.Globalization;
using Microsoft.EntityFrameworkCore;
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

    /// <summary>
    /// La funcion <c>perfiles_por_nombre</c> lleva el umbral escrito en la base (el operador
    /// indexado no lo recibe como argumento). Si alguien mueve la constante sin migrar la funcion,
    /// el nombre y el servicio tolerarian erratas con criterios distintos.
    /// </summary>
    [Fact]
    public async Task La_funcion_de_la_base_usa_el_mismo_umbral_que_el_codigo()
    {
        using var ctx = ContextoDePrueba.Crear();
        var ajuste = await ctx.Database.SqlQueryRaw<string>(
            "SELECT array_to_string(proconfig, ',') AS \"Value\" FROM pg_proc WHERE proname = 'perfiles_por_nombre'")
            .SingleAsync();

        Assert.Equal(
            "pg_trgm.word_similarity_threshold="
            + RepositorioCatalogoEfCore.UmbralSimilitud.ToString(CultureInfo.InvariantCulture),
            ajuste);
    }

    /// <summary>
    /// El nombre se busca por indice y no recorriendo a todos los prestadores. Con seqscan apagado
    /// el plan solo puede evitar el recorrido si el indice SIRVE para la expresion de la consulta.
    /// </summary>
    [Theory]
    [InlineData("normalizar_texto(nombre_publico) LIKE '%garcia%'")]
    [InlineData("'garcia' <% normalizar_texto(nombre_publico)")]
    public async Task El_nombre_del_prestador_se_busca_por_el_indice_de_trigramas(string condicion)
    {
        using var prueba = new ContextoDePrueba();
        await prueba.Ctx.Database.ExecuteSqlRawAsync("SET LOCAL enable_seqscan = off");
        await prueba.Ctx.Database.OpenConnectionAsync();
        await using var cmd = prueba.Ctx.Database.GetDbConnection().CreateCommand();
        cmd.Transaction = Microsoft.EntityFrameworkCore.Storage.DbContextTransactionExtensions
            .GetDbTransaction(prueba.Ctx.Database.CurrentTransaction!);
        cmd.CommandText = $"EXPLAIN SELECT id FROM perfiles_prestador WHERE {condicion}";

        var plan = new List<string>();
        await using (var lector = await cmd.ExecuteReaderAsync())
            while (await lector.ReadAsync()) plan.Add(lector.GetString(0));

        Assert.Contains(plan, l => l.Contains("ix_perfiles_prestador_nombre_trgm"));
    }
}
