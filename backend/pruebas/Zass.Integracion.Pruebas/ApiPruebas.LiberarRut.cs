using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Zass.Aplicacion.Identidad;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// Auditoria del 17-dic-2026, hallazgo 3 (RUT ajeno): API-92, el administrador libera un RUT, por
/// HTTP y contra la base real. Lo que se vigila: que la cuenta quede sin RUT, auditada y avisada;
/// que la dueña pueda registrarse despues con ese RUT y el usurpador ya no pueda ponerselo; y que
/// el endpoint tenga las puertas de siempre (administrador, CSRF, validacion).
/// </summary>
public partial class ApiPruebas
{
    private const string RutaLiberarRut = "/api/interno/cuentas/liberar-rut";
    private const string MotivoLiberar = "La dueña mandó copia de su carnet y lo revisamos.";

    /// <summary>Una cuenta de administrador con la sesion iniciada (el cliente queda con su cookie).</summary>
    private async Task<Guid> UnAdministradorConSesionAsync()
    {
        var (admin, adminId) = await UnaCuentaAsync("buscador");
        using (var ctx = ContextoDePrueba.Crear())
        {
            ctx.UsuarioRoles.Add(new UsuarioRol { UsuarioId = adminId, RolId = RolAdministradorId });
            await ctx.SaveChangesAsync();
        }
        await IniciarSesionAsync(admin);
        return adminId;
    }

    private static async Task<int> AvisosDeRutLiberadoAsync(Guid usuarioId)
    {
        using var ctx = ContextoDePrueba.Crear();
        return await ctx.Notificaciones.CountAsync(n =>
            n.DestinatarioId == usuarioId && n.Tipo == TipoNotificacion.RutLiberadoPorAdministrador);
    }

    [Fact]
    public async Task Liberar_rut_lo_quita_audita_avisa_y_deja_que_la_duena_se_registre()
    {
        var (usurpador, usurpadorId) = await UnaCuentaAsync("buscador");
        var rut = (await CuentaEnBaseAsync(usurpador)).Rut!;
        var adminId = await UnAdministradorConSesionAsync();

        var r = await PostConCsrfAsync(RutaLiberarRut, new { rut = ConPuntos(rut), motivo = MotivoLiberar });

        Assert.True(r.IsSuccessStatusCode, r.StatusCode + " " + await r.Content.ReadAsStringAsync());
        var cuenta = await CuentaEnBaseAsync(usurpador);
        Assert.Null(cuenta.Rut);
        Assert.Equal(EstadoCuenta.Activa, cuenta.Estado);
        Assert.Equal(1, await AvisosDeRutLiberadoAsync(usurpadorId));
        using (var ctx = ContextoDePrueba.Crear())
        {
            var auditado = await ctx.Auditoria.SingleAsync(a => a.Accion == "rut_liberado" && a.EntidadId == usurpadorId);
            Assert.Equal(adminId, auditado.ActorId);
            Assert.DoesNotContain(rut.Split('-')[0], auditado.Contexto ?? "");
        }

        // La dueña de verdad ya puede registrarse con su RUT.
        var duena = NuevoCorreo();
        Assert.Equal(HttpStatusCode.Created, (await RegistrarConRutAsync(rut, duena)).StatusCode);
        using (var ctx = ContextoDePrueba.Crear())
            Assert.Equal(duena, (await ctx.Usuarios.SingleAsync(u => u.Rut == rut)).Correo);

        // Y el usurpador, que ahora debe completar sus datos, no puede volver a ponerse ese RUT.
        await IniciarSesionAsync(usurpador);
        var completar = await CompletarDatosAsync(DatosValidos(rut));
        Assert.Equal(HttpStatusCode.Conflict, completar.StatusCode);
        Assert.Equal(ServicioRegistro.MensajeRutOcupado,
            JsonDocument.Parse(await completar.Content.ReadAsStringAsync()).RootElement.GetProperty("detail").GetString());
        Assert.Null((await CuentaEnBaseAsync(usurpador)).Rut);
    }

    [Fact]
    public async Task Liberar_un_rut_sin_cuenta_responde_404_y_no_encola_nada()
    {
        await UnAdministradorConSesionAsync();
        int antes;
        using (var ctx = ContextoDePrueba.Crear())
            antes = await ctx.Notificaciones.CountAsync(n => n.Tipo == TipoNotificacion.RutLiberadoPorAdministrador);

        string rutLibre;
        do rutLibre = DatosDeRegistro.Rut();
        while (await RutOcupadoAsync(rutLibre));

        var r = await PostConCsrfAsync(RutaLiberarRut, new { rut = rutLibre, motivo = MotivoLiberar });

        Assert.Equal(HttpStatusCode.NotFound, r.StatusCode);
        using var despues = ContextoDePrueba.Crear();
        Assert.Equal(antes, await despues.Notificaciones.CountAsync(n => n.Tipo == TipoNotificacion.RutLiberadoPorAdministrador));
    }

    private static async Task<bool> RutOcupadoAsync(string rut)
    {
        using var ctx = ContextoDePrueba.Crear();
        return await ctx.Usuarios.AnyAsync(u => u.Rut == rut);
    }

    [Fact]
    public async Task Quien_no_es_administrador_no_puede_liberar_un_rut()
    {
        var (usurpador, usurpadorId) = await UnaCuentaAsync("buscador");
        var rut = (await CuentaEnBaseAsync(usurpador)).Rut!;
        var (otro, _) = await UnaCuentaAsync("buscador");
        await IniciarSesionAsync(otro);

        var r = await PostConCsrfAsync(RutaLiberarRut, new { rut, motivo = MotivoLiberar });

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Equal(rut, (await CuentaEnBaseAsync(usurpador)).Rut);
        Assert.Equal(0, await AvisosDeRutLiberadoAsync(usurpadorId));
    }

    [Fact]
    public async Task Liberar_rut_sin_csrf_se_rechaza_aunque_sea_un_administrador()
    {
        var (usurpador, _) = await UnaCuentaAsync("buscador");
        var rut = (await CuentaEnBaseAsync(usurpador)).Rut!;
        await UnAdministradorConSesionAsync();

        var r = await _cliente.PostAsJsonAsync(RutaLiberarRut, new { rut, motivo = MotivoLiberar });

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
        Assert.Equal(rut, (await CuentaEnBaseAsync(usurpador)).Rut);
    }

    [Fact]
    public async Task Liberar_rut_con_motivo_vacio_o_digito_malo_responde_400_y_no_cambia_nada()
    {
        var (usurpador, _) = await UnaCuentaAsync("buscador");
        var rut = (await CuentaEnBaseAsync(usurpador)).Rut!;
        await UnAdministradorConSesionAsync();
        var cuerpo = rut.Split('-')[0];
        var dvMalo = Zass.Aplicacion.Comun.Rut.DigitoVerificador(int.Parse(cuerpo)) == '0' ? '1' : '0';

        var sinMotivo = await PostConCsrfAsync(RutaLiberarRut, new { rut, motivo = "" });
        var digitoMalo = await PostConCsrfAsync(RutaLiberarRut, new { rut = $"{cuerpo}-{dvMalo}", motivo = MotivoLiberar });

        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, digitoMalo.StatusCode);
        Assert.Contains("RUT no es válido", await digitoMalo.Content.ReadAsStringAsync());
        Assert.Equal(rut, (await CuentaEnBaseAsync(usurpador)).Rut);
    }
}
