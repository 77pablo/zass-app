using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Zass.Dominio.Identidad;
using Zass.Infraestructura.Datos;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// JQ-28 · API-89 a API-91. Los cupones desde el panel interno, contra zass_pruebas.
///
/// En la coleccion de la auditoria: <see cref="AuditoriaApiPruebas"/> vacia TBL-28 antes de cada
/// prueba, y en paralelo se llevaria las entradas que estas pruebas leen.
/// </summary>
[Collection(ColeccionAuditoria.Nombre)]
public class CuponesInternosApiPruebas : IAsyncLifetime
{
    private const string Contrasena = "contrasena-larga-1";

    private readonly AplicacionParaAuditoria _app = new();
    private readonly List<string> _codigos = new();
    private HttpClient _cliente = null!;

    public Task InitializeAsync()
    {
        _cliente = _app.CreateClient(new WebApplicationFactoryClientOptions
        {
            HandleCookies = true, AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost"),
        });
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        // Las pruebas SI pueden borrar: la API no. Solo lo que crearon ellas.
        if (_codigos.Count > 0)
        {
            await using var ctx = Contexto();
            await ctx.Cupones.Where(c => _codigos.Contains(c.Codigo)).ExecuteDeleteAsync();
        }
        _app.Dispose();
    }

    private string CodigoNuevo()
    {
        var codigo = "PRB" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        _codigos.Add(codigo);
        return codigo;
    }

    // ------------------------------------------------------------- la mutacion obligatoria

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    [InlineData(-5)]
    public async Task Crear_un_cupon_con_porcentaje_fuera_de_1_a_100_responde_400_y_no_lo_guarda(int porcentaje)
    {
        await EntrarComoAsync("administrador");
        var codigo = CodigoNuevo();

        var r = await PostAsync("/api/interno/cupones", new
        {
            codigo, porcentaje, venceEn = DateTime.UtcNow.AddDays(30), descripcion = "Prueba",
        });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        await using var ctx = Contexto();
        Assert.False(await ctx.Cupones.AnyAsync(c => c.Codigo == codigo));
    }

    [Fact]
    public async Task Crear_sin_vencimiento_responde_400()
    {
        await EntrarComoAsync("administrador");
        var r = await PostAsync("/api/interno/cupones", new { codigo = CodigoNuevo(), porcentaje = 10 });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    // ------------------------------------------------------------- el camino completo

    [Fact]
    public async Task El_administrador_crea_lista_desactiva_y_reactiva_y_queda_en_la_auditoria()
    {
        var actorId = await EntrarComoAsync("administrador");
        var codigo = CodigoNuevo();
        var vence = DateTime.UtcNow.AddDays(30);

        // En minusculas a proposito: se guarda en mayusculas.
        var creado = await PostAsync("/api/interno/cupones", new
        {
            codigo = codigo.ToLowerInvariant(), porcentaje = 15, venceEn = vence, descripcion = "Feria de diciembre",
        });
        Assert.Equal(HttpStatusCode.Created, creado.StatusCode);

        var lista = await _cliente.GetFromJsonAsync<JsonElement>("/api/interno/cupones");
        var fila = lista.EnumerateArray().Single(c => c.GetProperty("codigo").GetString() == codigo);
        Assert.Equal(15, fila.GetProperty("porcentaje").GetInt32());
        Assert.True(fila.GetProperty("activo").GetBoolean());
        Assert.True(fila.GetProperty("vigente").GetBoolean());

        var apagado = await PostAsync($"/api/interno/cupones/{codigo}/activo", new { activo = false });
        Assert.Equal(HttpStatusCode.OK, apagado.StatusCode);
        await using (var ctx = Contexto())
            Assert.False((await ctx.Cupones.SingleAsync(c => c.Codigo == codigo)).Activo);

        var encendido = await PostAsync($"/api/interno/cupones/{codigo}/activo", new { activo = true });
        Assert.Equal(HttpStatusCode.OK, encendido.StatusCode);

        await using (var ctx = Contexto())
        {
            Assert.True((await ctx.Cupones.SingleAsync(c => c.Codigo == codigo)).Activo);
            var acciones = await ctx.Auditoria
                .Where(a => a.ActorId == actorId && a.Entidad == "cupon")
                .OrderBy(a => a.Id).Select(a => a.Accion).ToListAsync();
            Assert.Equal(new[] { "crear_cupon", "desactivar_cupon", "activar_cupon" }, acciones);
        }
    }

    [Fact]
    public async Task Un_codigo_repetido_responde_409()
    {
        await EntrarComoAsync("administrador");
        var codigo = CodigoNuevo();
        var cuerpo = new { codigo, porcentaje = 10, venceEn = DateTime.UtcNow.AddDays(10) };

        Assert.Equal(HttpStatusCode.Created, (await PostAsync("/api/interno/cupones", cuerpo)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await PostAsync("/api/interno/cupones", cuerpo)).StatusCode);
    }

    // ------------------------------------------------------------- solo administrador

    [Fact]
    public async Task Quien_no_es_administrador_no_lista_ni_crea()
    {
        await EntrarComoAsync("verificador");
        var codigo = CodigoNuevo();

        var lista = await _cliente.GetAsync("/api/interno/cupones");
        var crear = await PostAsync("/api/interno/cupones", new
        {
            codigo, porcentaje = 10, venceEn = DateTime.UtcNow.AddDays(10),
        });

        Assert.Contains(lista.StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
        Assert.Contains(crear.StatusCode, new[] { HttpStatusCode.Forbidden, HttpStatusCode.NotFound });
        await using var ctx = Contexto();
        Assert.False(await ctx.Cupones.AnyAsync(c => c.Codigo == codigo));
    }

    // ------------------------------------------------------------- apoyo

    private static ZassDbContext Contexto() =>
        new(new DbContextOptionsBuilder<ZassDbContext>().UseNpgsql(Conexion.Cadena).Options);

    private async Task<HttpResponseMessage> PostAsync(string ruta, object cuerpo)
    {
        var csrf = await _cliente.GetFromJsonAsync<JsonElement>("/api/auth/csrf");
        using var req = new HttpRequestMessage(HttpMethod.Post, ruta) { Content = JsonContent.Create(cuerpo) };
        req.Headers.Add("X-CSRF-Token", csrf.GetProperty("token").GetString());
        return await _cliente.SendAsync(req);
    }

    /// <summary>Registra una cuenta, le da el rol y entra. Devuelve su id (el actor de la auditoria).</summary>
    private async Task<Guid> EntrarComoAsync(string rolCodigo)
    {
        var correo = $"cupones-{Guid.NewGuid():N}@zass.local";
        var reg = await _cliente.PostAsJsonAsync("/api/auth/registro", new
        {
            tipo = "particular", apellido = "Prueba", rut = DatosDeRegistro.Rut(), telefono = "+56 9 1234 5678",
            mayorDeEdad = true, correo, contrasena = Contrasena, nombre = "Usuario Cupones", rol = "buscador",
        });
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);

        Guid id;
        await using (var ctx = Contexto())
        {
            var usuario = await ctx.Usuarios.SingleAsync(u => u.Correo == correo);
            var rol = await ctx.Roles.SingleAsync(r => r.Codigo == rolCodigo);
            ctx.UsuarioRoles.Add(new UsuarioRol { UsuarioId = usuario.Id, RolId = rol.Id });
            await ctx.SaveChangesAsync();
            id = usuario.Id;
        }

        var entrar = await MfaDePrueba.EntrarAsync(_cliente, correo, Contrasena);
        Assert.Equal(HttpStatusCode.OK, entrar.StatusCode);
        return id;
    }
}

/// <summary>Las pruebas que escriben o vacian TBL-28 y no pueden correr a la vez.</summary>
[CollectionDefinition(Nombre)]
public sealed class ColeccionAuditoria
{
    public const string Nombre = "Auditoria";
}
