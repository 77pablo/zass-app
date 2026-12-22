using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Pruebas.Dobles;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;

namespace Zass.Aplicacion.Pruebas.Identidad;

/// <summary>
/// Auditoria 17-dic-2026, hallazgo 2 (parte con migracion): no se puede CREAR una segunda cuenta que
/// llega a la misma bandeja que una que ya existe. «pablo+zass@gmail.com» o «p.a.blo@gmail.com», con
/// «pablo@gmail.com» ya registrado, reciben EXACTAMENTE la respuesta del correo repetido (que es la de
/// un registro nuevo: 25-nov-2026) y el aviso le llega a la cuenta que ya existe.
///
/// <para>
/// Lo que se compara es la respuesta del correo EXACTO repetido contra la de la variante, cada una en
/// su propia base: si difirieran en cualquier cosa (codigo, mensaje, rol), el formulario volveria a
/// delatar quien tiene cuenta.
/// </para>
/// </summary>
public class CorreoCanonicoRegistroPruebas
{
    private sealed class Escenario
    {
        public readonly BaseEnMemoria Base = new();
        public readonly ColaEnMemoria Cola = new();
        public readonly AuditoriaEnMemoria Auditoria = new();
        public readonly ServicioRegistro Servicio;

        public Escenario()
        {
            Servicio = new ServicioRegistro(
                new RepositorioUsuariosEnMemoria(Base), new RepositorioPerfilesEnMemoria(Base),
                Base, new HashDeJuguete(), new SecretosDeterministas(), new RelojFijo(), Cola, Auditoria,
                new ContrasenasFiltradasNunca());
        }

        /// <summary>Registra la cuenta original y la deja verificada, sin avisos en la cola.</summary>
        public async Task<Usuario> ConCuentaAsync(string correo)
        {
            var r = await Servicio.RegistrarAsync(Cmd(correo));
            Assert.True(r.Exito, r.Mensaje);
            var u = Assert.Single(Base.Usuarios);
            u.CorreoVerificado = true;
            u.Estado = EstadoCuenta.Activa;
            Cola.Encoladas.Clear();
            Auditoria.Registros.Clear();
            return u;
        }
    }

    private static RegistrarCuentaCmd Cmd(string correo) =>
        new(correo, "contrasena-larga-1", "Pablo", "buscador");

    /// <summary>La respuesta del correo exacto repetido, la vara con que se mide la de la variante.</summary>
    private static async Task<Resultado<CuentaCreadaDto>> RespuestaConCorreoExactoAsync(string original)
    {
        var e = new Escenario();
        await e.ConCuentaAsync(original);
        return await e.Servicio.RegistrarAsync(Cmd(original));
    }

    [Theory]
    [InlineData("pablo@gmail.com", "pablo+zass@gmail.com")]
    [InlineData("pablo@gmail.com", "p.a.blo@gmail.com")]
    [InlineData("pablo@gmail.com", "PABLO@GoogleMail.com")]
    [InlineData("ana@empresa.cl", "ana+x@empresa.cl")]
    public async Task Una_variante_de_un_correo_con_cuenta_responde_igual_que_el_correo_exacto_y_avisa_a_la_existente(
        string original, string variante)
    {
        var exacto = await RespuestaConCorreoExactoAsync(original);
        var e = new Escenario();
        var existente = await e.ConCuentaAsync(original);

        var r = await e.Servicio.RegistrarAsync(Cmd(variante));

        // Misma respuesta que el correo exacto repetido, campo por campo.
        Assert.True(exacto.Exito, exacto.Mensaje);
        Assert.Equal(exacto.Exito, r.Exito);
        Assert.Equal(exacto.Codigo, r.Codigo);
        Assert.Equal(exacto.Mensaje, r.Mensaje);
        Assert.Equal(exacto.Valor!.Rol, r.Valor!.Rol);
        // Un id inventado, como en el correo exacto: ni el de la existente ni uno vacio.
        Assert.NotEqual(existente.Id, r.Valor.UsuarioId);
        Assert.NotEqual(Guid.Empty, r.Valor.UsuarioId);

        // No crea otra cuenta, y el aviso va a la que ya existia (a su correo, no a la variante).
        Assert.Same(existente, Assert.Single(e.Base.Usuarios));
        var aviso = Assert.Single(e.Cola.Encoladas);
        Assert.Equal(TipoNotificacion.RegistroConCorreoExistente, aviso.Tipo);
        Assert.Equal(existente.Id, aviso.DestinatarioId);
        Assert.Contains(e.Auditoria.Registros,
            a => a.Accion == "registro_con_correo_existente" && a.EntidadId == existente.Id);
    }

    /// <summary>Fuera de Gmail un punto SI distingue casillas: «a.na@» y «ana@» son dos personas.</summary>
    [Fact]
    public async Task Fuera_de_Gmail_el_punto_distingue_y_si_crea_la_cuenta()
    {
        var e = new Escenario();
        await e.ConCuentaAsync("ana@empresa.cl");

        var r = await e.Servicio.RegistrarAsync(Cmd("a.na@empresa.cl"));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(2, e.Base.Usuarios.Count);
        var nueva = Assert.Single(e.Base.Usuarios, u => u.Correo == "a.na@empresa.cl");
        Assert.Equal(nueva.Id, r.Valor!.UsuarioId);
        Assert.DoesNotContain(e.Cola.Encoladas, n => n.Tipo == TipoNotificacion.RegistroConCorreoExistente);
    }

    /// <summary>
    /// Al registrar se guarda el correo como se escribio (normalizado) y, aparte, la bandeja. Los
    /// valores esperados van escritos a mano: derivarlos de Texto.CorreoCanonico no vigilaria nada.
    /// </summary>
    [Fact]
    public async Task Al_registrar_se_guarda_el_correo_canonico()
    {
        var e = new Escenario();

        var r = await e.Servicio.RegistrarAsync(Cmd("  P.Ablo+Zass@GoogleMail.com "));

        Assert.True(r.Exito, r.Mensaje);
        var u = Assert.Single(e.Base.Usuarios);
        Assert.Equal("p.ablo+zass@googlemail.com", u.Correo);
        Assert.Equal("pablo@gmail.com", u.CorreoCanonico);
    }

    /// <summary>
    /// El canonico no se puede olvidar: lo fija la propia entidad cada vez que cambia el correo, sea
    /// quien sea quien lo asigne (el registro, una prueba o un sembrado).
    /// </summary>
    [Fact]
    public void Asignar_el_correo_fija_tambien_el_canonico()
    {
        var u = new Usuario { Correo = "Ana.Rojas+Ventas@Gmail.com" };
        Assert.Equal("anarojas@gmail.com", u.CorreoCanonico);

        u.Correo = "ana+x@empresa.cl";
        Assert.Equal("ana@empresa.cl", u.CorreoCanonico);
    }

    /// <summary>
    /// La baja reescribe el correo por uno que no es de nadie; el canonico tiene que seguirlo, o la
    /// cuenta eliminada retendria para siempre la bandeja de su ex dueña (y el indice unico le
    /// impediria volver a registrarse).
    /// </summary>
    [Fact]
    public void Anonimizar_suelta_tambien_el_canonico()
    {
        var u = new Usuario { Correo = "pablo@gmail.com" };

        u.Anonimizar();

        Assert.Equal($"eliminado-{u.Id:N}@zass.local", u.CorreoCanonico);
    }
}
