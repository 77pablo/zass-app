using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Puertos;
using Zass.Aplicacion.Pruebas.Dobles;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;

namespace Zass.Aplicacion.Pruebas.Identidad;

/// <summary>
/// Auditoria 17-dic-2026, hallazgo 4 (decision de Pablo, opcion a): el segundo paso del inicio de
/// sesion (API-79) tiene su PROPIO contador de fallos. Quien falla ahi ya escribio bien la
/// contraseña, asi que el umbral de 30 —pensado para que un extraño no bloquee cuentas ajenas
/// probando contraseñas— no aplica: 5 codigos malos seguidos bloquean la cuenta, y cada bloqueo
/// seguido dura el doble (15 min, 30, 1 h, 2 h...) hasta un tope de 24 h. Completar bien el
/// segundo paso reinicia la escalada. Cada fallo avisa a la dueña por correo, uno por dia.
///
/// <para>
/// Con 30 intentos cada 15 minutos para siempre, y 3 codigos validos de 10^6 por intento (ventana
/// TOTP de ±1 paso), quien tenia la contraseña acertaba el codigo con ~50 % de probabilidad en 80
/// dias.
/// </para>
/// </summary>
public class BloqueoDelSegundoPasoPruebas
{
    // RFC 6238, apendice B: la clave ASCII "12345678901234567890" en Base32.
    private const string SecretoRfc = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private const string Clave = "contrasena-larga-1";
    private const string CodigoMalo = "ZZZZZ-ZZZZZ"; // formato de respaldo; la cuenta no tiene ninguno

    private readonly BaseEnMemoria _base = new();
    private readonly RelojFijo _reloj = new();
    private readonly HashDeJuguete _hash = new();
    private readonly SecretosDeterministas _secretos = new();
    private readonly AuditoriaEnMemoria _auditoria = new();
    private readonly CifradoDeJuguete _cifrado = new();
    private readonly ColaEnMemoria _cola = new();
    private readonly ServicioSesion _sesion;
    private readonly ServicioMfa _mfa;

    public BloqueoDelSegundoPasoPruebas()
    {
        var usuarios = new RepositorioUsuariosEnMemoria(_base);
        _sesion = new ServicioSesion(usuarios, new RepositorioSesionesEnMemoria(_base),
            _base, _hash, _secretos, _reloj, _auditoria, _cola);
        _mfa = new ServicioMfa(usuarios, _base, _hash, _secretos, _cifrado, _reloj, _auditoria, _sesion, _cola);
    }

    /// <summary>MFA puesto a mano (sin el alta), para que la cola no traiga el correo de activacion.</summary>
    private Usuario ConMfa()
    {
        var u = new Usuario
        {
            Correo = "rosa@correo.cl", Nombre = "Rosa", HashContrasena = _hash.Hash(Clave),
            Estado = EstadoCuenta.Activa, CorreoVerificado = true,
            MfaActivadoEn = _reloj.Ahora,
            MfaCodigosRespaldo = Array.Empty<string>(),
        };
        u.MfaSecretoCifrado = _cifrado.Cifrar(SecretoRfc, ServicioMfa.DatosAsociados(u.Id));
        _base.Usuarios.Add(u);
        return u;
    }

    /// <summary>La contraseña buena (la tiene quien prueba) y el desafio que entrega.</summary>
    private async Task<string> DesafioAsync()
    {
        var r = await _sesion.EntrarAsync(new IniciarSesionCmd("rosa@correo.cl", Clave));
        Assert.True(r.Exito, r.Mensaje);
        return r.Valor!.Desafio!.Desafio;
    }

    /// <summary>
    /// <paramref name="veces"/> codigos malos con UN desafio: un fallo no lo gasta, asi que quien
    /// prueba no necesita volver a pasar por la contraseña.
    /// </summary>
    private async Task FallarSegundoPasoAsync(int veces)
    {
        var desafio = await DesafioAsync();
        for (var i = 0; i < veces; i++)
            Assert.False((await _mfa.SegundoPasoAsync(new SegundoPasoCmd(desafio, CodigoMalo))).Exito);
    }

    private TimeSpan? BloqueoRestante(Usuario u) => u.BloqueadaHasta is { } hasta ? hasta - _reloj.Ahora : null;

    /// <summary>Hoy hacen falta 30 (el umbral de la contraseña). Son 5.</summary>
    [Fact]
    public async Task Cinco_codigos_malos_seguidos_en_el_segundo_paso_bloquean_la_cuenta()
    {
        var u = ConMfa();

        await FallarSegundoPasoAsync(4);
        Assert.False(u.EstaBloqueada(_reloj.Ahora));

        await FallarSegundoPasoAsync(1);
        Assert.True(u.EstaBloqueada(_reloj.Ahora));
        Assert.Equal(TimeSpan.FromMinutes(15), BloqueoRestante(u));

        // Bloqueada, ni la contraseña da un desafio nuevo.
        Assert.False((await _sesion.EntrarAsync(new IniciarSesionCmd("rosa@correo.cl", Clave))).Exito);
    }

    /// <summary>Hoy el bloqueo dura 15 minutos fijos y se puede repetir sin fin.</summary>
    [Fact]
    public async Task El_segundo_bloqueo_seguido_dura_el_doble()
    {
        var u = ConMfa();

        await FallarSegundoPasoAsync(5);
        Assert.Equal(TimeSpan.FromMinutes(15), BloqueoRestante(u));

        _reloj.Avanzar(TimeSpan.FromMinutes(15));
        await FallarSegundoPasoAsync(5);
        Assert.Equal(TimeSpan.FromMinutes(30), BloqueoRestante(u));
    }

    /// <summary>
    /// Candado con literales: 15 min, 30, 1 h, 2 h, 4 h, 8 h, 16 h, y desde ahi 24 h, que es el tope.
    /// Los numeros van escritos a mano, no sacados de las constantes que vigilan.
    /// </summary>
    [Fact]
    public async Task La_escalada_dobla_hasta_un_tope_de_24_horas()
    {
        var u = ConMfa();
        var esperados = new[] { 15, 30, 60, 120, 240, 480, 960, 1440, 1440, 1440 };

        foreach (var minutos in esperados)
        {
            await FallarSegundoPasoAsync(5);
            Assert.Equal(TimeSpan.FromMinutes(minutos), BloqueoRestante(u));
            _reloj.Avanzar(TimeSpan.FromMinutes(minutos));
        }
    }

    /// <summary>
    /// La escalada solo se reinicia cuando la persona completa bien el segundo paso: dos bloqueos
    /// seguidos (15 y 30 min), una entrada correcta, y el bloqueo siguiente vuelve a 15 minutos.
    /// </summary>
    [Fact]
    public async Task Un_segundo_paso_correcto_reinicia_la_escalada()
    {
        var u = ConMfa();
        await FallarSegundoPasoAsync(5);
        Assert.Equal(TimeSpan.FromMinutes(15), BloqueoRestante(u));
        _reloj.Avanzar(TimeSpan.FromMinutes(15));
        await FallarSegundoPasoAsync(5);
        Assert.Equal(TimeSpan.FromMinutes(30), BloqueoRestante(u));
        _reloj.Avanzar(TimeSpan.FromMinutes(30));

        var bien = await _mfa.SegundoPasoAsync(new SegundoPasoCmd(
            await DesafioAsync(), Totp.Codigo(SecretoRfc, Totp.PasoDe(_reloj.Ahora))));
        Assert.True(bien.Exito, bien.Mensaje);

        await FallarSegundoPasoAsync(5);
        Assert.Equal(TimeSpan.FromMinutes(15), BloqueoRestante(u));
    }

    /// <summary>
    /// Un fallo del segundo paso quiere decir que alguien tiene la contraseña: la dueña recibe un
    /// correo con el PRIMER fallo, no recien al bloquearse. Uno por dia como mucho (un intruso que
    /// sigue probando no le llena la bandeja); al dia siguiente, otro. Hoy no sale ninguno hasta el
    /// fallo numero 30.
    /// </summary>
    [Fact]
    public async Task El_fallo_del_segundo_paso_encola_un_correo_a_la_duena_uno_por_dia()
    {
        var u = ConMfa();
        int CorreosALaDuena() => _cola.Encoladas.Count(n => n.DestinatarioId == u.Id && n.Canal == CanalNotificacion.Correo);

        await FallarSegundoPasoAsync(1);
        Assert.Equal(1, CorreosALaDuena());

        // Mas fallos el mismo dia, y hasta el bloqueo: ningun correo mas.
        await FallarSegundoPasoAsync(4);
        Assert.True(u.EstaBloqueada(_reloj.Ahora));
        Assert.Equal(1, CorreosALaDuena());

        _reloj.Avanzar(TimeSpan.FromDays(1));
        await FallarSegundoPasoAsync(1);
        Assert.Equal(2, CorreosALaDuena());
    }

    // ------------------------------------------------------------ Con los miembros nuevos

    /// <summary>Candado de las constantes, con literales (no derivados de lo que vigila).</summary>
    [Fact]
    public void Son_cinco_fallos_quince_minutos_y_tope_de_veinticuatro_horas()
    {
        Assert.Equal(5, ServicioMfa.FallosDelSegundoPasoParaBloquear);
        Assert.Equal(TimeSpan.FromMinutes(15), ServicioMfa.PrimerBloqueoDelSegundoPaso);
        Assert.Equal(TimeSpan.FromHours(24), ServicioMfa.TopeDelBloqueoDelSegundoPaso);
        // El de la contraseña no se mueve: sigue en 30 y 15 minutos.
        Assert.Equal(30, ServicioSesion.IntentosParaBloquear);
    }

    /// <summary>
    /// Contadores separados: los codigos malos no suman al de la contraseña (con 30 sigue sin
    /// poder bloquear cuentas ajenas quien solo prueba contraseñas).
    /// </summary>
    [Fact]
    public async Task Los_fallos_del_segundo_paso_no_suman_al_contador_de_la_contrasena()
    {
        var u = ConMfa();

        await FallarSegundoPasoAsync(4);

        Assert.Equal(0, u.IntentosFallidos);
        Assert.Equal(4, u.MfaFallosSeguidos);
    }

    /// <summary>«Seguidos»: entrar bien por el segundo paso pone el contador en cero.</summary>
    [Fact]
    public async Task Un_segundo_paso_correcto_reinicia_el_contador_de_fallos()
    {
        var u = ConMfa();
        await FallarSegundoPasoAsync(4);

        var bien = await _mfa.SegundoPasoAsync(new SegundoPasoCmd(
            await DesafioAsync(), Totp.Codigo(SecretoRfc, Totp.PasoDe(_reloj.Ahora))));
        Assert.True(bien.Exito, bien.Mensaje);
        Assert.Equal(0, u.MfaFallosSeguidos);

        await FallarSegundoPasoAsync(4);
        Assert.False(u.EstaBloqueada(_reloj.Ahora));
    }

    /// <summary>
    /// La contraseña correcta sola (con MFA activo) NO reinicia nada: si lo hiciera, bastaria
    /// alternarla con los codigos para probar sin fin.
    /// </summary>
    [Fact]
    public async Task La_contrasena_correcta_sola_no_reinicia_los_fallos_del_segundo_paso()
    {
        var u = ConMfa();
        await FallarSegundoPasoAsync(4);

        await DesafioAsync();
        Assert.Equal(4, u.MfaFallosSeguidos);

        await FallarSegundoPasoAsync(1);
        Assert.True(u.EstaBloqueada(_reloj.Ahora));
    }

    /// <summary>Los fallos durante el bloqueo no cuentan, ni lo alargan, ni suben la escalada.</summary>
    [Fact]
    public async Task Los_fallos_durante_el_bloqueo_no_lo_alargan_ni_suben_la_escalada()
    {
        var u = ConMfa();
        var desafio = await DesafioAsync();
        for (var i = 0; i < 5; i++)
            await _mfa.SegundoPasoAsync(new SegundoPasoCmd(desafio, CodigoMalo));
        var hasta = u.BloqueadaHasta;

        for (var i = 0; i < 20; i++)
            Assert.False((await _mfa.SegundoPasoAsync(new SegundoPasoCmd(desafio, CodigoMalo))).Exito);

        Assert.Equal(hasta, u.BloqueadaHasta);
        Assert.Equal(1, u.MfaBloqueosSeguidos);
        Assert.Equal(0, u.MfaFallosSeguidos);
        Assert.Single(_auditoria.Registros, e => e.Accion == "cuenta_bloqueada_por_intentos");
    }

    /// <summary>El correo es el propio del codigo fallido, con su asunto, y no lleva token.</summary>
    [Fact]
    public async Task El_correo_del_fallo_es_el_del_codigo_fallido()
    {
        var u = ConMfa();

        await FallarSegundoPasoAsync(1);

        var aviso = Assert.Single(_cola.Encoladas);
        Assert.Equal(TipoNotificacion.MfaCodigoFallido, aviso.Tipo);
        Assert.Equal(u.Id, aviso.DestinatarioId);
        Assert.Equal(CanalNotificacion.Correo, aviso.Canal);
        Assert.Equal(ServicioMfa.AsuntoDelCodigoFallido, aviso.Asunto);
        // La carga lleva la hora del intento (texto aprobado por Pablo el 17-dic: «Hoy a las {hora}»).
        Assert.NotNull(CargaDeAviso.LeerCampo(aviso.Cuerpo, "hora"));
    }

    /// <summary>
    /// La hora del correo y el «uno por dia» van en hora de CHILE, no del servidor (UTC). Los
    /// instantes son a proposito de madrugada UTC: ahi el dia UTC ya cambio y el de Chile no, asi
    /// que una hora o un dia en UTC no aciertan por casualidad. Uno en verano (UTC-3) y otro en
    /// invierno (UTC-4): un desfase fijo tampoco acierta.
    /// </summary>
    [Theory]
    [InlineData("2026-12-18T01:30:00Z", "22:30", "2026-12-17")]
    [InlineData("2026-07-01T01:30:00Z", "21:30", "2026-06-30")]
    public void El_aviso_lleva_la_hora_y_el_dia_de_Chile(string instanteUtc, string hora, string dia)
    {
        var ahora = DateTime.Parse(instanteUtc, null, System.Globalization.DateTimeStyles.AdjustToUniversal);
        var id = Guid.NewGuid();

        var aviso = ServicioMfa.AvisoDeCodigoFallido(id, ahora);

        Assert.Equal(hora, CargaDeAviso.LeerCampo(aviso.Cuerpo, "hora"));
        Assert.Equal($"mfa-codigo-fallido:{id:N}:{dia}", aviso.ClaveIdempotencia);
    }

    /// <summary>
    /// «Uno por dia» es un dia de Chile: las 10:00 y las 22:30 del mismo dia chileno caen en dos
    /// dias UTC distintos, y no deben mandar dos correos.
    /// </summary>
    [Fact]
    public void Dos_fallos_del_mismo_dia_de_Chile_comparten_la_clave_aunque_cambie_el_dia_UTC()
    {
        var id = Guid.NewGuid();
        var manana = new DateTime(2026, 12, 17, 13, 0, 0, DateTimeKind.Utc);  // 10:00 en Chile
        var noche = new DateTime(2026, 12, 18, 1, 30, 0, DateTimeKind.Utc);   // 22:30 en Chile

        Assert.Equal(ServicioMfa.AvisoDeCodigoFallido(id, manana).ClaveIdempotencia,
                     ServicioMfa.AvisoDeCodigoFallido(id, noche).ClaveIdempotencia);
    }
}
