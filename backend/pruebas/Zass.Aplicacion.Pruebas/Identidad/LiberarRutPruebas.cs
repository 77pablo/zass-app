using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Pruebas.Dobles;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;

namespace Zass.Aplicacion.Pruebas.Identidad;

/// <summary>
/// Auditoria del 17-dic-2026, hallazgo 3 (RUT ajeno). Quien registraba el RUT de otra persona y
/// confirmaba SU correo se quedaba con el para siempre: la dueña de verdad veia «Este RUT ya tiene
/// una cuenta» y el aviso le llegaba al correo del usurpador. Decision de Pablo (opcion A): reclamo
/// a somoszaschile@gmail.com y un administrador libera el RUT (API-92).
///
/// <para>
/// Lo que vigilan: liberar deja la cuenta sin RUT (y nada mas: ni credenciales, ni perfil, ni la
/// borra), queda auditado con el administrador y el motivo, y la cuenta afectada recibe un correo;
/// despues, la dueña puede registrarse con ese RUT y el usurpador no puede volver a ponerselo. Y
/// los dos mensajes que hoy son un callejon sin salida dicen a donde escribir.
/// </para>
/// </summary>
public class LiberarRutPruebas
{
    private const string RutAjeno = "11111111-1";
    private const string Motivo = "La dueña mandó copia de su carnet por correo y la revisamos.";

    private readonly BaseEnMemoria _base = new();
    private readonly RelojFijo _reloj = new();
    private readonly HashDeJuguete _hash = new();
    private readonly SecretosDeterministas _secretos = new();
    private readonly ColaEnMemoria _cola = new();
    private readonly AuditoriaEnMemoria _auditoria = new();
    private readonly ServicioRegistro _servicio;

    public LiberarRutPruebas()
    {
        _servicio = new ServicioRegistro(
            new RepositorioUsuariosEnMemoria(_base),
            new RepositorioPerfilesEnMemoria(_base),
            _base, _hash, _secretos, _reloj, _cola, _auditoria, new ContrasenasFiltradasNunca());
    }

    /// <summary>Una cuenta verificada y con sus datos completos, «actualizada» hace una semana.</summary>
    private Usuario UnaCuenta(string correo, string? rut)
    {
        var u = new Usuario
        {
            Correo = correo, Nombre = "Eva", Apellido = "Intrusa", Tipo = TipoCuenta.Particular, Rut = rut,
            Telefono = "+56 9 1111 2222", MayorDeEdadConfirmadoEn = _reloj.Ahora.AddDays(-30),
            HashContrasena = _hash.Hash("contrasena-larga-1"),
            Estado = EstadoCuenta.Activa, CorreoVerificado = true,
            CreadoEn = _reloj.Ahora.AddDays(-30), ActualizadoEn = _reloj.Ahora.AddDays(-7),
        };
        _base.Usuarios.Add(u);
        return u;
    }

    private static RegistrarCuentaCmd RegistroCon(string correo, string rut) =>
        new(correo, "contrasena-larga-1", "Ana", "buscador", "particular",
            Apellido: "Rojas", Rut: rut, Telefono: "+56 9 1234 5678", MayorDeEdad: true);

    // ------------------------------------------------------------------- liberar

    [Fact]
    public async Task Liberar_quita_el_RUT_audita_al_administrador_con_el_motivo_y_avisa_a_la_cuenta()
    {
        var usurpadora = UnaCuenta("usurpadora@correo.cl", RutAjeno);
        var hashAntes = usurpadora.HashContrasena;
        var admin = UnaCuenta("admin@zass.cl", null);

        // Escrito como lo escribe la gente: con puntos.
        var r = await _servicio.LiberarRutPorAdministradorAsync(
            admin.Id, new LiberarRutCmd("11.111.111-1", "  " + Motivo + "  "), "198.51.100.4");

        Assert.True(r.Exito, r.Mensaje);
        Assert.Null(usurpadora.Rut);
        Assert.Equal(_reloj.Ahora, usurpadora.ActualizadoEn);
        // Decision de Pablo: no toca credenciales ni la borra.
        Assert.Equal(hashAntes, usurpadora.HashContrasena);
        Assert.Equal(EstadoCuenta.Activa, usurpadora.Estado);
        Assert.Contains(usurpadora, _base.Usuarios);
        Assert.Equal(1, _base.Guardados);

        var auditado = Assert.Single(_auditoria.Registros, a => a.Accion == "rut_liberado");
        Assert.Equal("usuario", auditado.Entidad);
        Assert.Equal(usurpadora.Id, auditado.EntidadId);
        Assert.Equal(admin.Id, auditado.ActorId);
        Assert.Equal("198.51.100.4", auditado.IpOrigen);
        Assert.Contains("copia de su carnet", auditado.Contexto);
        // El RUT no queda en claro en la auditoria: la cuenta se identifica por su id.
        Assert.DoesNotContain("11111111", auditado.Contexto);
        Assert.DoesNotContain("11.111.111", auditado.Contexto);

        var aviso = Assert.Single(_cola.Encoladas);
        Assert.Equal(TipoNotificacion.RutLiberadoPorAdministrador, aviso.Tipo);
        Assert.Equal(usurpadora.Id, aviso.DestinatarioId);
        Assert.Equal(CanalNotificacion.Correo, aviso.Canal);
        Assert.Equal(_reloj.Ahora, aviso.ProgramadaPara);
        Assert.DoesNotContain("11111111", aviso.Cuerpo);
        Assert.DoesNotContain("11111111", aviso.ClaveIdempotencia);
    }

    [Fact]
    public async Task Tras_liberar_la_duena_puede_registrarse_con_ese_RUT()
    {
        UnaCuenta("usurpadora@correo.cl", RutAjeno);
        var admin = UnaCuenta("admin@zass.cl", null);

        // Control: antes de liberar, el callejon sin salida.
        var antes = await _servicio.RegistrarAsync(RegistroCon("duena@correo.cl", "11.111.111-1"));
        Assert.Equal(Fallas.RutConCuenta, antes.Codigo);

        Assert.True((await _servicio.LiberarRutPorAdministradorAsync(admin.Id, new LiberarRutCmd(RutAjeno, Motivo))).Exito);
        var despues = await _servicio.RegistrarAsync(RegistroCon("duena@correo.cl", "11.111.111-1"));

        Assert.True(despues.Exito, despues.Mensaje);
        Assert.Equal("duena@correo.cl", Assert.Single(_base.Usuarios, u => u.Rut == RutAjeno).Correo);
    }

    [Fact]
    public async Task Tras_liberar_el_usurpador_no_puede_volver_a_ponerse_ese_RUT()
    {
        var usurpadora = UnaCuenta("usurpadora@correo.cl", RutAjeno);
        var admin = UnaCuenta("admin@zass.cl", null);
        await _servicio.LiberarRutPorAdministradorAsync(admin.Id, new LiberarRutCmd(RutAjeno, Motivo));
        await _servicio.RegistrarAsync(RegistroCon("duena@correo.cl", RutAjeno));

        var r = await _servicio.CompletarDatosAsync(usurpadora.Id, new CompletarDatosCuentaCmd(
            "particular", "Intrusa", "11.111.111-1", "+56 9 1111 2222", MayorDeEdad: true));

        Assert.Equal(Fallas.Conflicto, r.Codigo);
        Assert.Equal(ServicioRegistro.MensajeRutOcupado, r.Mensaje);
        Assert.Null(usurpadora.Rut);
    }

    [Fact]
    public async Task Un_RUT_sin_cuenta_falla_como_no_encontrado_y_no_cambia_nada()
    {
        var otra = UnaCuenta("otra@correo.cl", RutAjeno);
        var admin = UnaCuenta("admin@zass.cl", null);

        var r = await _servicio.LiberarRutPorAdministradorAsync(admin.Id, new LiberarRutCmd("22.222.222-2", Motivo));

        Assert.False(r.Exito);
        Assert.Equal(Fallas.NoEncontrado, r.Codigo);
        Assert.Equal(RutAjeno, otra.Rut);
        Assert.Empty(_cola.Encoladas);
        Assert.DoesNotContain(_auditoria.Registros, a => a.Accion == "rut_liberado");
        Assert.Equal(0, _base.Guardados);
    }

    // ------------------------------------------------------------------- validacion (API-92)

    [Theory]
    [InlineData("11.111.111-2", Motivo)]                 // digito verificador malo
    [InlineData("", Motivo)]                             // sin RUT
    [InlineData("11.111.111-1", "")]                     // sin motivo
    [InlineData("11.111.111-1", "corto")]                // motivo de menos de 10
    public void La_validacion_rechaza_un_RUT_malo_o_un_motivo_vacio_o_corto(string rut, string motivo)
    {
        var r = new ValidadorLiberarRut().Validate(new LiberarRutCmd(rut, motivo));

        Assert.False(r.IsValid);
    }

    [Fact]
    public void La_validacion_rechaza_un_motivo_de_mas_de_500()
    {
        var r = new ValidadorLiberarRut().Validate(new LiberarRutCmd("11.111.111-1", new string('a', 501)));

        Assert.False(r.IsValid);
    }

    [Fact]
    public void La_validacion_dice_que_el_RUT_no_es_valido_en_el_campo_del_RUT()
    {
        var r = new ValidadorLiberarRut().Validate(new LiberarRutCmd("11.111.111-2", Motivo));

        var error = Assert.Single(r.Errors);
        Assert.Equal(nameof(LiberarRutCmd.Rut), error.PropertyName);
        Assert.Equal("Ese RUT no es válido. Revisa el número y el dígito verificador.", error.ErrorMessage);
    }

    [Fact]
    public void La_validacion_deja_pasar_un_RUT_y_un_motivo_buenos()
    {
        var r = new ValidadorLiberarRut().Validate(new LiberarRutCmd("11.111.111-1", Motivo));

        Assert.True(r.IsValid, string.Join("; ", r.Errors.Select(e => e.ErrorMessage)));
    }

    // ------------------------------------------------------------------- los mensajes con salida

    /// <summary>
    /// Literal a proposito (no derivado de la constante del correo): si alguien cambia la direccion
    /// o la frase aprobada, esta prueba tiene que caer.
    /// </summary>
    [Fact]
    public void El_mensaje_del_registro_con_RUT_ocupado_dice_a_donde_reclamar()
    {
        Assert.Equal(
            "Este RUT ya tiene una cuenta en ZASS!. Enviamos un mensaje al correo con que se creó esa cuenta, "
            + "con un enlace para entrar y otro para crear una contraseña nueva. Si este RUT es tuyo y no "
            + "creaste esa cuenta, escríbenos a somoszaschile@gmail.com y lo revisamos.",
            ServicioRegistro.MensajeRutConCuenta);
    }

    /// <summary>
    /// ES-2 es el mismo callejon: una cuenta antigua que completa sus datos con su RUT y lo encuentra
    /// tomado no puede seguir usando ZASS!. Lleva la misma frase.
    /// </summary>
    [Fact]
    public void El_mensaje_de_completar_datos_con_RUT_ocupado_dice_a_donde_reclamar()
    {
        Assert.Equal(
            "Ya existe una cuenta con ese RUT. Si es tuya, entra con tu correo. Si este RUT es tuyo y no "
            + "creaste esa cuenta, escríbenos a somoszaschile@gmail.com y lo revisamos.",
            ServicioRegistro.MensajeRutOcupado);
    }

    [Fact]
    public async Task El_registro_con_RUT_ocupado_responde_con_la_frase_del_reclamo()
    {
        UnaCuenta("usurpadora@correo.cl", RutAjeno);

        var r = await _servicio.RegistrarAsync(RegistroCon("duena@correo.cl", RutAjeno));

        Assert.Equal(Fallas.RutConCuenta, r.Codigo);
        Assert.EndsWith("Si este RUT es tuyo y no creaste esa cuenta, escríbenos a somoszaschile@gmail.com y lo revisamos.", r.Mensaje);
    }
}
