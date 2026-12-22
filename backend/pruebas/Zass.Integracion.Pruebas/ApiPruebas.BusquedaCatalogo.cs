using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// API-88 <c>GET /api/catalogo/buscar?q=</c> (autocompletado de la barra) por HTTP, contra el
/// catalogo que sembraron las migraciones.
///
/// En Chile se escribe sin tildes en el celular: «tasacion» tiene que encontrar «Tasación
/// comercial» (servicio 101) y «construccion» el rubro «Arquitectura y construcción» (rubro 4).
///
/// OJO con el rojo: la base del CI (postgis/postgis:17-3.5) se crea con locale en_US.UTF-8, donde
/// lower('Ó') SI pliega. La que cae con la comparacion por lower() en CUALQUIER locale es la
/// escrita SIN tilde, porque «tasacion» no esta dentro de «tasación» ni en minusculas. La escrita
/// en mayusculas CON tilde podria pasar en el CI por casualidad del locale; esta igual, porque en
/// produccion (locale C) no lo hace.
/// </summary>
public partial class ApiPruebas
{
    private async Task<JsonElement> BuscarEnElCatalogoAsync(string q)
    {
        var respuesta = await _cliente.GetAsync($"/api/catalogo/buscar?q={Uri.EscapeDataString(q)}");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var json = await respuesta.Content.ReadFromJsonAsync<JsonDocument>();
        return json!.RootElement;
    }

    private static IReadOnlyList<string> Nombres(JsonElement lista) =>
        lista.EnumerateArray().Select(e => e.GetProperty("nombre").GetString()!).ToList();

    [Theory]
    [InlineData("tasacion")]
    [InlineData("TASACION")]
    [InlineData("TASACIÓN")]
    [InlineData("Tasación")]
    public async Task Buscar_en_el_catalogo_encuentra_el_servicio_escrito_con_o_sin_tilde(string q)
    {
        var resultado = await BuscarEnElCatalogoAsync(q);

        Assert.Contains("Tasación comercial", Nombres(resultado.GetProperty("servicios")));
    }

    [Theory]
    [InlineData("construccion")]
    [InlineData("CONSTRUCCION")]
    [InlineData("CONSTRUCCIÓN")]
    public async Task Buscar_en_el_catalogo_encuentra_el_rubro_escrito_con_o_sin_tilde(string q)
    {
        var resultado = await BuscarEnElCatalogoAsync(q);

        Assert.Contains("Arquitectura y construcción", Nombres(resultado.GetProperty("rubros")));
    }

    /// <summary>
    /// Lo nuevo en RUBROS (pg_trgm como RESPALDO): «contruccion» (sin la «s») o «arquitetura»
    /// (sin la «c») encuentran «Arquitectura y construcción», porque lo exacto no halla nada y
    /// entra el parecido. La precisión del caso limpio la vigilan `Los_rubros_se_filtran_con_q`
    /// (q=contab → 1) y `Buscar_por_nombre...`. Mutante que caza esta: comentar la consulta de
    /// respaldo (fuzzy) de RepositorioCatalogoEfCore.RubrosActivosAsync.
    /// </summary>
    [Theory]
    [InlineData("contruccion")]
    [InlineData("arquitetura")]
    public async Task Buscar_en_el_catalogo_encuentra_el_rubro_con_una_errata(string q)
    {
        var resultado = await BuscarEnElCatalogoAsync(q);

        Assert.Contains("Arquitectura y construcción", Nombres(resultado.GetProperty("rubros")));
    }

    /// <summary>
    /// Lo nuevo (pg_trgm): tolera una ERRATA. «tasacion comercila», «tasasion comercial» o
    /// «tazacion comercial» —una letra cambiada— encuentran «Tasación comercial» (servicio 101).
    /// Antes no: el LIKE exigia la subcadena exacta. Mutante que lo caza: comentar la rama
    /// <c>OR (length(palabra) ... word_similarity(...))</c> de RepositorioCatalogoEfCore.BuscarServiciosAsync.
    /// </summary>
    [Theory]
    [InlineData("tasacion comercila")]
    [InlineData("tasasion comercial")]
    [InlineData("tazacion comercial")]
    public async Task Buscar_en_el_catalogo_tolera_una_errata(string q)
    {
        var resultado = await BuscarEnElCatalogoAsync(q);

        Assert.Contains("Tasación comercial", Nombres(resultado.GetProperty("servicios")));
    }

    /// <summary>
    /// Lo nuevo: el ORDEN de las palabras no importa. «comercial tasacion» encuentra «Tasación
    /// comercial». Antes no: se comparaba la frase entera como una sola subcadena. Mutante que lo
    /// caza: volver a comparar la clave completa con un solo <c>LIKE '%'||clave||'%'</c>.
    /// </summary>
    [Fact]
    public async Task Buscar_en_el_catalogo_no_depende_del_orden_de_las_palabras()
    {
        var resultado = await BuscarEnElCatalogoAsync("comercial tasacion");

        Assert.Contains("Tasación comercial", Nombres(resultado.GetProperty("servicios")));
    }

    /// <summary>
    /// El fuzzy NO degrada en ruido: una consulta sin trigramas en comun con nada
    /// («zzzzzz») sigue devolviendo vacio, no medio catalogo.
    /// </summary>
    [Fact]
    public async Task Buscar_en_el_catalogo_con_un_texto_sin_parecido_no_devuelve_servicios()
    {
        var resultado = await BuscarEnElCatalogoAsync("zzzzzz");

        Assert.Equal(0, resultado.GetProperty("servicios").GetArrayLength());
    }

    /// <summary>Puros espacios o puros signos: nada se rompe y no sale el catalogo entero.</summary>
    [Theory]
    [InlineData("      ")]
    [InlineData("%%")]
    [InlineData("__")]
    [InlineData("\u0301\u0301")]   // dos tildes sueltas: la clave queda vacia
    public async Task Buscar_en_el_catalogo_con_espacios_o_signos_no_devuelve_nada(string q)
    {
        var resultado = await BuscarEnElCatalogoAsync(q);

        Assert.Equal(0, resultado.GetProperty("rubros").GetArrayLength());
        Assert.Equal(0, resultado.GetProperty("servicios").GetArrayLength());
    }

    /// <summary>
    /// Un texto de mas de 100 caracteres no es algo que se escriba en una barra de busqueda: se
    /// contesta vacio sin ir a la base.
    ///
    /// El texto esta armado para que, SIN el tope, SI encontrara algo: la clave comprime los
    /// espacios, asi que «tasacion» + 120 espacios + «comercial» queda en «tasacion comercial».
    /// Asi la prueba distingue «se acoto» de «no encontro nada».
    /// </summary>
    [Fact]
    public async Task Buscar_en_el_catalogo_con_un_texto_demasiado_largo_no_devuelve_nada()
    {
        var q = "tasacion" + new string(' ', 120) + "comercial";
        var resultado = await BuscarEnElCatalogoAsync(q);

        Assert.Equal(0, resultado.GetProperty("rubros").GetArrayLength());
        Assert.Equal(0, resultado.GetProperty("servicios").GetArrayLength());
    }
}
