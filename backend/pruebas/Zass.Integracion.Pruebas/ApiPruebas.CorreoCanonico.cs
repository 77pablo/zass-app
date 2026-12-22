using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Zass.Dominio.Comun;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// Auditoria 17-dic-2026, hallazgo 2 (parte con migracion), por HTTP: API-08 con una variante de
/// Gmail de un correo que ya tiene cuenta responde EXACTAMENTE igual (codigo, ubicacion y cuerpo)
/// que con el correo exacto, no crea otra cuenta y le escribe a la cuenta que ya existe.
/// </summary>
public partial class ApiPruebas
{
    /// <summary>Un correo de Gmail que esta prueba crea (y borra al final).</summary>
    private string NuevoCorreoDeGmail(out string marca)
    {
        marca = Guid.NewGuid().ToString("N");
        var correo = $"apican{marca}@gmail.com";
        _correosCreados.Add(correo);
        return correo;
    }

    private Task<HttpResponseMessage> RegistrarConCorreoAsync(string correo) =>
        _cliente.PostAsJsonAsync("/api/auth/registro", new
        {
            tipo = "particular", apellido = "Prueba", rut = DatosDeRegistro.Rut(), telefono = "+56 9 1234 5678",
            mayorDeEdad = true, correo, contrasena = "contrasena-larga-1", nombre = "Pablo", rol = "buscador",
        });

    /// <summary>
    /// El cuerpo con el id inventado reemplazado por una marca fija: es aleatorio en cada respuesta
    /// (a proposito: uno repetido delataria el caso), y todo lo demas tiene que ser identico.
    /// </summary>
    private static async Task<string> SinIdAsync(HttpResponseMessage r)
    {
        var json = JsonNode.Parse(await r.Content.ReadAsStringAsync())!.AsObject();
        Assert.True(Guid.TryParse(json["usuarioId"]!.GetValue<string>(), out _));
        json["usuarioId"] = "<id>";
        return json.ToJsonString();
    }

    [Fact]
    public async Task Una_variante_de_Gmail_de_un_correo_con_cuenta_responde_igual_que_el_correo_exacto()
    {
        // Dos dueñas distintas: el aviso sale una vez por hora y cuenta, y se quiere ver que la
        // variante lo dispara por si sola.
        var duenaExacta = NuevoCorreoDeGmail(out _);
        var duenaVariante = NuevoCorreoDeGmail(out var marca);
        Assert.Equal(HttpStatusCode.Created, (await RegistrarConCorreoAsync(duenaExacta)).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await RegistrarConCorreoAsync(duenaVariante)).StatusCode);
        await MarcarVerificadaAsync(duenaExacta);
        await MarcarVerificadaAsync(duenaVariante);

        // Por si la variante llegara a crear cuenta (la prueba en rojo): que tambien se borre.
        _correosCreados.Add($"api.can{marca}+zass@googlemail.com");
        var exacto = await RegistrarConCorreoAsync(duenaExacta);
        var variante = await RegistrarConCorreoAsync($"Api.Can{marca}+zass@GoogleMail.com");

        Assert.Equal(HttpStatusCode.Created, exacto.StatusCode);
        Assert.Equal(exacto.StatusCode, variante.StatusCode);
        Assert.Equal(exacto.Headers.Location, variante.Headers.Location);
        Assert.Equal(await SinIdAsync(exacto), await SinIdAsync(variante));

        using var ctx = ContextoDePrueba.Crear();
        Assert.Equal(0, await ctx.Usuarios.CountAsync(u => u.Correo == $"api.can{marca}+zass@googlemail.com"));
        Assert.Equal(1, await ctx.Usuarios.CountAsync(u => u.CorreoCanonico == duenaVariante));
        Assert.Equal(1, await AvisosDeCorreoAsync(duenaVariante, TipoNotificacion.RegistroConCorreoExistente));
    }
}
