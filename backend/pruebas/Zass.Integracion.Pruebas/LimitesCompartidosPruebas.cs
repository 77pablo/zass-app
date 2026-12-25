using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// Muchas personas detras de una misma IP (redes moviles) no se bloquean entre ellas, y aun asi
/// insistir contra una cuenta desde una IP se corta igual que siempre.
/// </summary>
public class LimitesCompartidosPruebas : IAsyncLifetime
{
    private readonly List<string> _cuentas = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        using var ctx = ContextoDePrueba.Crear();
        foreach (var correo in _cuentas)
            await ctx.Usuarios.Where(u => u.Correo == correo).ExecuteDeleteAsync();
    }

    private const string IpDelOperador = "203.0.113.5";

    private static async Task<HttpStatusCode> EntrarAsync(HttpClient c, string correo, string ip = IpDelOperador)
    {
        var p = new HttpRequestMessage(HttpMethod.Post, "/api/auth/sesion")
        {
            Content = JsonContent.Create(new { correo, contrasena = "contrasena-equivocada-1" }),
        };
        p.Headers.Add(AplicacionConProxy.CabeceraRemota, ip);
        return (await c.SendAsync(p)).StatusCode;
    }

    private static string UnCorreo() => $"limite-{Guid.NewGuid():N}@zass.local";

    /// <summary>Los 5 son un literal a proposito: es el valor por omision, que aqui no se configura.</summary>
    [Fact]
    public async Task Contra_un_mismo_correo_el_sexto_intento_se_corta_y_los_demas_correos_siguen_entrando()
    {
        using var app = new AplicacionConProxy();
        using var c = app.Cliente();
        var atacado = UnCorreo();

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, await EntrarAsync(c, atacado));
        Assert.Equal(HttpStatusCode.TooManyRequests, await EntrarAsync(c, atacado));

        // La vecina de la misma red no paga por el otro.
        Assert.Equal(HttpStatusCode.Unauthorized, await EntrarAsync(c, UnCorreo()));
        // Y la dueña de la cuenta, desde su propia red, tampoco.
        Assert.Equal(HttpStatusCode.Unauthorized, await EntrarAsync(c, atacado, "198.51.100.7"));
    }

    [Fact]
    public async Task Escribir_el_mismo_buzon_con_alias_o_mayusculas_no_da_un_cupo_nuevo()
    {
        using var app = new AplicacionConProxy();
        using var c = app.Cliente();
        var nombre = $"limite{Guid.NewGuid():N}";

        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, await EntrarAsync(c, $"{nombre}+{i}@zass.local"));

        Assert.Equal(HttpStatusCode.TooManyRequests, await EntrarAsync(c, $"{nombre.ToUpperInvariant()}@zass.local"));
    }

    [Theory]
    [InlineData("/api/auth/contrasena/recuperar")]
    [InlineData("/api/auth/correo/reenviar")]
    public async Task Los_endpoints_que_mandan_correos_tambien_tienen_tope_por_correo(string ruta)
    {
        using var app = new AplicacionConProxy();
        using var c = app.Cliente();
        var correo = UnCorreo();

        for (var i = 0; i < 5; i++)
            Assert.NotEqual(HttpStatusCode.TooManyRequests, (await c.PostAsJsonAsync(ruta, new { correo })).StatusCode);

        var sexta = await c.PostAsJsonAsync(ruta, new { correo });
        Assert.Equal(HttpStatusCode.TooManyRequests, sexta.StatusCode);
        Assert.Equal("application/problem+json", sexta.Content.Headers.ContentType?.MediaType);
        Assert.Equal("900", sexta.Headers.GetValues("Retry-After").Single());
    }

    /// <summary>Una pagina de resultados trae hasta 24 fotos: no pueden dejar a nadie sin buscar.</summary>
    [Fact]
    public async Task Las_fotos_no_gastan_el_cupo_publico()
    {
        using var app = new AplicacionConProxy(limitePublico: 1);
        using var c = app.Cliente();

        for (var i = 0; i < 24; i++)
            Assert.Equal(HttpStatusCode.NotFound, (await c.GetAsync($"/api/archivos/fotos/no-existe-{i}.webp")).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await c.GetAsync("/api/rubros")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await c.GetAsync("/api/rubros")).StatusCode);
    }

    /// <summary>
    /// Con sesion se cuenta por cuenta, no por IP. Es lo que exige que el limitador corra despues
    /// de la autenticacion: con el orden anterior las dos personas compartian contador.
    /// </summary>
    [Fact]
    public async Task Dos_personas_con_sesion_en_la_misma_IP_no_comparten_cupo()
    {
        using var app = new AplicacionConProxy(limitePublico: 1,
            extra: new Dictionary<string, string?> { ["Zass:Tasa:CuentaP"] = "2" });
        using var ana = await ConSesionAsync(app);
        using var beto = await ConSesionAsync(app);

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.OK, (await ana.GetAsync("/api/rubros")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await ana.GetAsync("/api/rubros")).StatusCode);

        for (var i = 0; i < 2; i++)
            Assert.Equal(HttpStatusCode.OK, (await beto.GetAsync("/api/rubros")).StatusCode);
    }

    private async Task<HttpClient> ConSesionAsync(AplicacionConProxy app)
    {
        const string contrasena = "contrasena-larga-1";
        var correo = UnCorreo();
        _cuentas.Add(correo);
        var c = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true, AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost"),
        });

        var alta = await c.PostAsJsonAsync("/api/auth/registro", new
        {
            tipo = "particular", nombre = "Persona", apellido = "Prueba", rut = DatosDeRegistro.Rut(),
            telefono = "+56 9 1234 5678", mayorDeEdad = true, correo, contrasena, rol = "buscador",
        });
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);

        var entrada = await c.PostAsJsonAsync("/api/auth/sesion", new { correo, contrasena });
        Assert.Equal(HttpStatusCode.OK, entrada.StatusCode);
        return c;
    }
}
