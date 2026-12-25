using Zass.Aplicacion.Agenda;
using Zass.Aplicacion.Catalogo;
using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Pruebas.Dobles;
using Zass.Aplicacion.Suscripciones;
using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Pruebas.Agenda;

/// <summary>
/// MOD-06, el ciclo de vida de la cita: CU-13 responder, CU-14 cancelar y reprogramar, CS-12
/// asistencia. Las transiciones de PR-06 (estados-cita.md) y quién puede hacer qué en cada
/// estado.
///
/// Lo que NO está aquí: el abrazo mortal de CC-06 con dos reprogramaciones cruzadas de
/// verdad. Eso necesita dos transacciones compitiendo y vive en integración. Aquí sí se
/// comprueba que el servicio PIDA el bloqueo ordenado y fije la espera, que es la parte que
/// una lista puede contestar.
/// </summary>
public class CicloDeLaCitaPruebas
{
    private static readonly DateTime Ahora = new(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);

    private readonly BaseEnMemoria _base = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly AuditoriaEnMemoria _auditor = new();
    private readonly RepositorioAgendaEnMemoria _repo;
    private readonly ServicioAgenda _servicio;

    private readonly Usuario _buscador;
    private readonly Usuario _duenoPrestador;
    private readonly PerfilPrestador _prestador;
    private readonly PrestadorServicio _automatico;
    private readonly PrestadorServicio _manual;

    private AutorDeCambio ComoBuscador => new(_buscador.Id, null);
    private AutorDeCambio ComoPrestador => new(_duenoPrestador.Id, _prestador.Id);
    private AutorDeCambio ComoDesconocido => new(Guid.NewGuid(), Guid.NewGuid());

    public CicloDeLaCitaPruebas()
    {
        _base.Rubros.Add(new Rubro { Id = 1, Codigo = "derecho", Nombre = "Derecho", Activo = true });
        _base.Servicios.Add(new Servicio
        {
            Id = 201, RubroId = 1, Nombre = "Consulta inicial",
            NombreNormalizado = "consulta inicial", EsCatalogo = true,
        });
        _base.Planes.Add(new Plan
        {
            Id = 1, Codigo = "prueba", Nombre = "Prueba", PrecioMensual = 0,
            DiasPrueba = 30, Activo = true,
        });

        _buscador = new Usuario
        {
            Correo = "buscador@zass.local", HashContrasena = "x",
            Nombre = "Ana Pérez", CorreoVerificado = true, Estado = EstadoCuenta.Activa,
        };
        _duenoPrestador = new Usuario
        {
            Correo = "prestador@zass.local", HashContrasena = "x",
            Nombre = "Pablo Espinoza", CorreoVerificado = true, Estado = EstadoCuenta.Activa,
        };
        _base.Usuarios.Add(_buscador);
        _base.Usuarios.Add(_duenoPrestador);

        _prestador = new PerfilPrestador
        {
            UsuarioId = _duenoPrestador.Id, RubroId = 1, Slug = "estudio-espinoza",
            NombrePublico = "Estudio Espinoza", Estado = EstadoPerfil.Publicado,
            PublicadoEn = Ahora.AddDays(-5),
        };
        _base.PerfilesPrestador.Add(_prestador);

        _automatico = new PrestadorServicio
        {
            PerfilPrestadorId = _prestador.Id, ServicioId = 201,
            DuracionMinutos = 30, ModoAgenda = ModoAgenda.Automatico, Activo = true,
        };
        _manual = new PrestadorServicio
        {
            PerfilPrestadorId = _prestador.Id, ServicioId = 201,
            DuracionMinutos = 30, ModoAgenda = ModoAgenda.Manual, Activo = true,
        };
        _base.PrestadorServicios.Add(_automatico);
        _base.PrestadorServicios.Add(_manual);

        _base.Suscripciones.Add(new Suscripcion
        {
            PerfilPrestadorId = _prestador.Id, PlanId = 1,
            Estado = EstadoSuscripcion.Activa,
            IniciaEn = Ahora.AddDays(-5), VigenteHasta = Ahora.AddDays(25),
        });

        _repo = new RepositorioAgendaEnMemoria(_base);
        _servicio = new ServicioAgenda(
            _repo, _base, _reloj, _auditor,
            new ContactosEnMemoria(_base),
            new ServicioCatalogo(new RepositorioCatalogoEnMemoria(_base), _base, _reloj, _auditor),
            new ServicioIdentidad(
                new RepositorioUsuariosEnMemoria(_base), new RepositorioPerfilesEnMemoria(_base)),
            new ServicioSuscripciones(
                new RepositorioSuscripcionesEnMemoria(_base), _base, _reloj, _auditor,
                new ColaEnMemoria()),
            _avisos);
    }

    /// <summary>Los avisos de cita (JQ-1). Una cola propia, separada de la de suscripciones.</summary>
    private readonly ColaEnMemoria _avisos = new();

    private BloqueHorario UnBloque(
        DateTime? inicio = null, PrestadorServicio? de = null,
        EstadoBloque estado = EstadoBloque.Libre)
    {
        var servicio = de ?? _automatico;
        var desde = inicio ?? Ahora.AddDays(1).Date.AddHours(10);
        var b = new BloqueHorario
        {
            DisponibilidadId = Guid.NewGuid(),
            PerfilPrestadorId = servicio.PerfilPrestadorId,
            PrestadorServicioId = servicio.Id,
            InicioEn = desde,
            FinEn = desde.AddMinutes(servicio.DuracionMinutos),
            Estado = estado,
        };
        _base.Bloques.Add(b);
        return b;
    }

    /// <summary>Una cita ya creada por el camino normal, para no fabricarla a mano.</summary>
    private async Task<(Cita Cita, BloqueHorario Bloque)> UnaCitaAsync(
        DateTime? inicio = null, PrestadorServicio? de = null)
    {
        var b = UnBloque(inicio, de);
        var r = await _servicio.AgendarAsync(new AgendarCmd(
            _buscador.Id, b.Id, $"clave-{Guid.NewGuid():N}", "Consulta por arriendo"));
        Assert.True(r.Exito, r.Mensaje);
        return (_base.Citas.Single(c => c.Id == r.Valor!.Id), b);
    }

    // ========================================================= CU-13 responder

    [Fact]
    public async Task El_prestador_confirma_una_solicitada_y_el_bloque_sigue_reservado()
    {
        var (cita, bloque) = await UnaCitaAsync(de: _manual);
        Assert.Equal(EstadoCita.Solicitada, cita.Estado);

        var r = await _servicio.ConfirmarAsync(cita.Id, ComoPrestador);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(nameof(EstadoCita.Confirmada), r.Valor!.Estado);
        Assert.Equal(EstadoBloque.Reservado, bloque.Estado);
        Assert.Null(cita.ExpiraEn);   // ya no hay plazo que vencer
    }

    [Fact]
    public async Task El_rechazo_libera_la_hora_para_quien_sea()
    {
        var (cita, bloque) = await UnaCitaAsync(de: _manual);

        var r = await _servicio.RechazarAsync(cita.Id, ComoPrestador, "Ese día estoy en terreno");

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(nameof(EstadoCita.Rechazada), r.Valor!.Estado);
        Assert.Equal(EstadoBloque.Libre, bloque.Estado);
        Assert.Equal("Ese día estoy en terreno",
            _base.CambiosCita.Single(c => c.Tipo == TipoCambio.Rechazo).Motivo);
    }

    /// <summary>RN-S4-03: pasado el plazo de 24 h ya no se confirma, se expiró.</summary>
    [Fact]
    public async Task Pasado_el_plazo_de_24_horas_ya_no_se_puede_confirmar()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(5), de: _manual);
        _reloj.Avanzar(ServicioAgenda.PlazoDeRespuestaManual + TimeSpan.FromMinutes(1));

        var r = await _servicio.ConfirmarAsync(cita.Id, ComoPrestador);

        Assert.Equal(Fallas.Conflicto, r.Codigo);
        Assert.Contains("24 horas", r.Mensaje);
    }

    [Fact]
    public async Task Una_cita_automatica_ya_viene_confirmada_y_no_se_vuelve_a_confirmar()
    {
        var (cita, _) = await UnaCitaAsync();

        var r = await _servicio.ConfirmarAsync(cita.Id, ComoPrestador);

        Assert.Equal(Fallas.Conflicto, r.Codigo);
    }

    /// <summary>
    /// El buscador NO confirma su propia cita: eso convertiría el modo manual en automático.
    /// Y recibe el mismo 404 que un desconocido, no un 403.
    /// </summary>
    [Fact]
    public async Task El_buscador_no_puede_confirmar_su_propia_cita()
    {
        var (cita, _) = await UnaCitaAsync(de: _manual);

        var delBuscador = await _servicio.ConfirmarAsync(cita.Id, ComoBuscador);
        var deUnExtrano = await _servicio.ConfirmarAsync(cita.Id, ComoDesconocido);

        Assert.Equal(Fallas.NoEncontrado, delBuscador.Codigo);
        Assert.Equal(deUnExtrano.Mensaje, delBuscador.Mensaje);
        Assert.Equal(EstadoCita.Solicitada, cita.Estado);
    }

    // ========================================================= CU-14 cancelar

    [Theory]
    [InlineData(true)]    // el buscador
    [InlineData(false)]   // el prestador
    public async Task Los_dos_lados_pueden_cancelar_con_tiempo(bool esElBuscador)
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(3));

        var r = await _servicio.CancelarAsync(new CancelarCitaCmd(
            cita.Id, esElBuscador ? ComoBuscador : ComoPrestador, $"c-{Guid.NewGuid():N}", null));

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(nameof(EstadoCita.Cancelada), r.Valor!.Estado);
        Assert.Equal(EstadoBloque.Libre, bloque.Estado);
        Assert.False(_base.CambiosCita.Single(c => c.Tipo == TipoCambio.Cancelacion).EsTardio);
    }

    /// <summary>RN-S4-04. Lo que distingue una cancelación tardía es que queda marcada.</summary>
    [Fact]
    public async Task Cancelar_con_menos_de_doce_horas_queda_marcado_como_tardio()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(6));

        var r = await _servicio.CancelarAsync(new CancelarCitaCmd(
            cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", "Se me cruzó una reunión"));

        Assert.True(r.Exito, r.Mensaje);
        var cambio = _base.CambiosCita.Single(c => c.Tipo == TipoCambio.Cancelacion);
        Assert.True(cambio.EsTardio);
        Assert.Equal("Se me cruzó una reunión", cambio.Motivo);
    }

    /// <summary>
    /// Y en una tardía el motivo es OBLIGATORIO: quien se queda con la hora vacía a última
    /// hora merece saber por qué.
    /// </summary>
    [Fact]
    public async Task Una_cancelacion_tardia_sin_motivo_se_rechaza_y_no_cambia_nada()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(6));

        var r = await _servicio.CancelarAsync(new CancelarCitaCmd(
            cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", null));

        Assert.Equal(Fallas.ReglaDeNegocio, r.Codigo);
        Assert.Contains("12 horas", r.Mensaje);
        Assert.Equal(EstadoCita.Confirmada, cita.Estado);
        Assert.Equal(EstadoBloque.Reservado, bloque.Estado);
    }

    /// <summary>
    /// RN-S4-08: un reintento de red no debe producir un segundo aviso de cancelación. La
    /// segunda llamada devuelve lo mismo en vez de un conflicto.
    /// </summary>
    [Fact]
    public async Task Cancelar_dos_veces_no_es_un_conflicto_ni_deja_dos_cambios()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var clave = $"c-{Guid.NewGuid():N}";

        var primera = await _servicio.CancelarAsync(new CancelarCitaCmd(cita.Id, ComoBuscador, clave, null));
        var segunda = await _servicio.CancelarAsync(new CancelarCitaCmd(cita.Id, ComoBuscador, clave, null));

        Assert.True(primera.Exito);
        Assert.True(segunda.Exito, segunda.Mensaje);
        Assert.Equal(primera.Valor!.Id, segunda.Valor!.Id);
        Assert.Single(_base.CambiosCita, c => c.Tipo == TipoCambio.Cancelacion);
    }

    [Fact]
    public async Task Un_extrano_no_puede_cancelar_la_cita_de_otro()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));

        var r = await _servicio.CancelarAsync(new CancelarCitaCmd(
            cita.Id, ComoDesconocido, $"c-{Guid.NewGuid():N}", null));

        Assert.Equal(Fallas.NoEncontrado, r.Codigo);
        Assert.Equal(EstadoCita.Confirmada, cita.Estado);
    }

    // ========================================================= CU-14 reprogramar

    /// <summary>
    /// RN-S4-05: reprogramar es cancelar y crear. Las dos cosas que importan son que el
    /// vínculo se conserve y que las dos horas queden en el estado correcto.
    /// </summary>
    [Fact]
    public async Task Reprogramar_cierra_la_vieja_crea_una_nueva_y_mueve_las_dos_horas()
    {
        var (cita, viejo) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var nuevo = UnBloque(inicio: Ahora.AddDays(4));

        var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, nuevo.Id, ComoBuscador, $"r-{Guid.NewGuid():N}", "Me surgió un viaje"));

        Assert.True(r.Exito, r.Mensaje);
        Assert.True(r.Valor!.Nueva);
        Assert.NotEqual(cita.Id, r.Valor.Id);
        Assert.Equal(nameof(EstadoCita.Confirmada), r.Valor.Estado);

        Assert.Equal(EstadoCita.Reprogramada, cita.Estado);
        Assert.Equal(EstadoBloque.Libre, viejo.Estado);
        Assert.Equal(EstadoBloque.Reservado, nuevo.Estado);
    }

    /// <summary>
    /// `cita_origen_id` apunta SIEMPRE a la primera de la cadena, no a la anterior: así la
    /// elegibilidad de reseña está a un salto y no hay eslabones intermedios que romper
    /// (estados-cita.md, sección 4). Tres reprogramaciones seguidas lo demuestran.
    /// </summary>
    [Fact]
    public async Task La_cadena_de_reprogramaciones_apunta_siempre_a_la_primera()
    {
        var (primera, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var actual = primera.Id;

        for (var i = 0; i < 3; i++)
        {
            var destino = UnBloque(inicio: Ahora.AddDays(5 + i));
            var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
                actual, destino.Id, ComoBuscador, $"r{i}-{Guid.NewGuid():N}", null));
            Assert.True(r.Exito, r.Mensaje);
            actual = r.Valor!.Id;
        }

        var cadena = _base.Citas.Where(c => c.Id != primera.Id).ToList();
        Assert.Equal(3, cadena.Count);
        Assert.All(cadena, c => Assert.Equal(primera.Id, c.CitaOrigenId));
        Assert.Null(primera.CitaOrigenId);
    }

    [Fact]
    public async Task La_nueva_cita_conserva_la_nota_y_el_modo_de_la_vieja()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var nuevo = UnBloque(inicio: Ahora.AddDays(4));

        var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, nuevo.Id, ComoBuscador, $"r-{Guid.NewGuid():N}", null));

        Assert.Equal("Consulta por arriendo", r.Valor!.NotaBuscador);
        Assert.Equal(cita.Modo.ToString(), r.Valor.Modo);
    }

    /// <summary>
    /// Sección 5 de estados-cita.md. El prestador puede mover su hora dentro de las 2 horas y
    /// el buscador no: es la agenda del prestador, y si le surge un imprevisto impedírselo
    /// solo produce una inasistencia.
    /// </summary>
    [Fact]
    public async Task Dentro_de_las_dos_horas_el_prestador_puede_mover_y_el_buscador_no()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        _reloj.Avanzar(TimeSpan.FromHours(2));   // falta 1 hora para la cita
        var destino = UnBloque(inicio: Ahora.AddDays(2));

        var delBuscador = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, destino.Id, ComoBuscador, $"r-{Guid.NewGuid():N}", null));
        Assert.Equal(Fallas.ReglaDeNegocio, delBuscador.Codigo);
        Assert.Contains("cancelarla", delBuscador.Mensaje);

        var delPrestador = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, destino.Id, ComoPrestador, $"r-{Guid.NewGuid():N}", null));
        Assert.True(delPrestador.Exito, delPrestador.Mensaje);
    }

    [Fact]
    public async Task No_se_reprograma_a_una_hora_de_otro_servicio()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var deOtroServicio = UnBloque(inicio: Ahora.AddDays(4), de: _manual);

        var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, deOtroServicio.Id, ComoBuscador, $"r-{Guid.NewGuid():N}", null));

        Assert.Equal(Fallas.Validacion, r.Codigo);
        Assert.Contains("mismo servicio", r.Mensaje);
    }

    [Fact]
    public async Task No_se_reprograma_a_una_hora_que_otro_ya_tomo()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var ocupado = UnBloque(inicio: Ahora.AddDays(4), estado: EstadoBloque.Reservado);

        var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, ocupado.Id, ComoBuscador, $"r-{Guid.NewGuid():N}", null));

        Assert.Equal(Fallas.Conflicto, r.Codigo);
    }

    [Fact]
    public async Task Reprogramar_a_la_misma_hora_no_hace_nada()
    {
        var (cita, viejo) = await UnaCitaAsync(inicio: Ahora.AddDays(3));

        var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, viejo.Id, ComoBuscador, $"r-{Guid.NewGuid():N}", null));

        Assert.Equal(Fallas.Validacion, r.Codigo);
        Assert.Equal(EstadoCita.Confirmada, cita.Estado);
    }

    [Fact]
    public async Task Una_cita_cancelada_ya_no_se_reprograma()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        await _servicio.CancelarAsync(new CancelarCitaCmd(cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", null));
        var destino = UnBloque(inicio: Ahora.AddDays(4));

        var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, destino.Id, ComoBuscador, $"r-{Guid.NewGuid():N}", null));

        Assert.Equal(Fallas.Conflicto, r.Codigo);
    }

    /// <summary>
    /// El mismo envío dos veces devuelve la misma cita nueva, no dos: reprogramar toca dos
    /// bloques y un reintento podría dejar uno libre y otro reservado (api-rest.md).
    /// </summary>
    [Fact]
    public async Task Reprogramar_dos_veces_con_la_misma_clave_devuelve_la_misma_cita()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var destino = UnBloque(inicio: Ahora.AddDays(4));
        var clave = $"r-{Guid.NewGuid():N}";

        var primera = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, destino.Id, ComoBuscador, clave, null));
        var segunda = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, destino.Id, ComoBuscador, clave, null));

        Assert.True(primera.Valor!.Nueva);
        Assert.False(segunda.Valor!.Nueva);
        Assert.Equal(primera.Valor.Id, segunda.Valor.Id);
        Assert.Equal(2, _base.Citas.Count);   // la vieja y la nueva, nada más
    }

    /// <summary>
    /// CC-06, la parte que una lista sí puede contestar: que se pida el bloqueo de los DOS
    /// bloques en una sola consulta ordenada, y que se fije la espera máxima. Que el orden
    /// evite el abrazo mortal se prueba en integración.
    /// </summary>
    [Fact]
    public async Task Reprogramar_bloquea_los_dos_bloques_juntos_y_fija_la_espera()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var destino = UnBloque(inicio: Ahora.AddDays(4));

        await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, destino.Id, ComoBuscador, $"r-{Guid.NewGuid():N}", null));

        Assert.Equal(1, _repo.BloqueosDeDosFilas);
        Assert.Equal(ServicioAgenda.EsperaDeBloqueo, _repo.EsperaFijada);
    }

    // ========================================================= CS-12 asistencia

    [Theory]
    [InlineData(true, EstadoCita.Realizada)]
    [InlineData(false, EstadoCita.NoAsistio)]
    public async Task El_prestador_marca_la_asistencia_y_el_bloque_queda_vencido(
        bool asistio, EstadoCita esperado)
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.PendienteAsistencia;   // lo hará A-09 cuando pase la hora

        var r = await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, asistio);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(esperado.ToString(), r.Valor!.Estado);
        Assert.Equal(EstadoBloque.Vencido, bloque.Estado);
    }

    /// <summary>
    /// La defensa que cierra CU-16, y la más importante de este archivo: si el buscador
    /// pudiera marcar su propia asistencia, bastaría agendar y automarcar para fabricar
    /// elegibilidad de reseña.
    /// </summary>
    [Fact]
    public async Task El_buscador_no_puede_marcar_su_propia_asistencia()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.PendienteAsistencia;

        var r = await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoBuscador, asistio: true);

        Assert.Equal(Fallas.NoEncontrado, r.Codigo);
        Assert.Equal(EstadoCita.PendienteAsistencia, cita.Estado);
        Assert.False(await _servicio.CitaRealizadaAsync(_buscador.Id, _prestador.Id));
    }

    /// <summary>
    /// Y tampoco antes de que pase la hora: sin esto se podría marcar realizada una cita
    /// futura y reseñar sin que el servicio hubiera ocurrido.
    /// </summary>
    [Fact]
    public async Task No_se_marca_asistencia_de_una_cita_que_todavia_no_ocurrio()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));

        var r = await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, asistio: true);

        Assert.Equal(Fallas.Conflicto, r.Codigo);
        Assert.Equal(EstadoCita.Confirmada, cita.Estado);
    }

    [Fact]
    public async Task Marcar_asistencia_habilita_la_resena()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.PendienteAsistencia;

        await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, asistio: true);

        Assert.True(await _servicio.CitaRealizadaAsync(_buscador.Id, _prestador.Id));
    }

    // ========================================================= CS-12, la mitad del cliente

    /// <summary>
    /// Decisión de Pablo (11-nov-2026). `asistio: false` del prestador ya no es «no pasó
    /// nada»: es una acusación al CLIENTE, y eso deja a la cita sin reseña.
    /// </summary>
    [Fact]
    public async Task El_prestador_marca_que_falto_el_cliente_y_el_cliente_no_puede_resenar()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.PendienteAsistencia;

        var r = await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, asistio: false);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(FaltaEnCita.Cliente, cita.QuienFalto);
        Assert.False(await _servicio.CitaRealizadaAsync(_buscador.Id, _prestador.Id));
    }

    /// <summary>La otra mitad: el cliente dice que lo dejaron plantado, y sí puede reseñar.</summary>
    [Fact]
    public async Task El_cliente_marca_que_falto_el_prestador_y_si_puede_resenar()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.PendienteAsistencia;

        var r = await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(EstadoCita.NoAsistio, cita.Estado);
        Assert.Equal(FaltaEnCita.Prestador, cita.QuienFalto);
        Assert.Equal(EstadoBloque.Vencido, bloque.Estado);
        Assert.True(await _servicio.CitaRealizadaAsync(_buscador.Id, _prestador.Id));
    }

    /// <summary>
    /// «Cada parte solo puede acusar a la otra». El prestador no tiene por dónde decir que
    /// faltó él mismo, y el buscador no tiene por dónde decir que faltó él: lo impide la
    /// forma de los métodos, pero esto comprueba que además el papel se verifica. El
    /// prestador que llame al endpoint del cliente recibe el MISMO 404 que un desconocido.
    /// </summary>
    [Fact]
    public async Task El_prestador_no_puede_acusarse_a_si_mismo_por_el_camino_del_cliente()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.PendienteAsistencia;

        var r = await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoPrestador);

        Assert.Equal(Fallas.NoEncontrado, r.Codigo);
        Assert.Equal(FaltaEnCita.Nadie, cita.QuienFalto);
        Assert.Equal(EstadoCita.PendienteAsistencia, cita.Estado);
    }

    [Fact]
    public async Task Un_desconocido_no_puede_acusar_a_nadie()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.PendienteAsistencia;

        var r = await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoDesconocido);

        Assert.Equal(Fallas.NoEncontrado, r.Codigo);
        Assert.Equal(FaltaEnCita.Nadie, cita.QuienFalto);
    }

    /// <summary>
    /// El desenlace que importa de verdad: si se contradicen, la reseña se bloquea y la cita
    /// cae en la cola interna de revisión. No gana el que habló primero.
    /// </summary>
    [Theory]
    [InlineData(true)]    // habla primero el prestador
    [InlineData(false)]   // habla primero el cliente
    public async Task Si_los_dos_se_acusan_la_resena_se_bloquea_y_la_cita_queda_en_la_cola(
        bool primeroElPrestador)
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.PendienteAsistencia;

        if (primeroElPrestador)
        {
            Assert.True((await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, false)).Exito);
            Assert.True((await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador)).Exito);
        }
        else
        {
            Assert.True((await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador)).Exito);
            Assert.True((await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, false)).Exito);
        }

        Assert.Equal(FaltaEnCita.Discrepancia, cita.QuienFalto);
        Assert.False(await _servicio.CitaRealizadaAsync(_buscador.Id, _prestador.Id));
        Assert.Contains(await _servicio.CitasEnDisputaAsync(), c => c.Id == cita.Id);
    }

    /// <summary>Una cita con una sola versión NO entra en la cola: no hay nada que revisar.</summary>
    [Fact]
    public async Task Una_inasistencia_sin_contradiccion_no_entra_en_la_cola_de_revision()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.PendienteAsistencia;

        await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, asistio: false);

        Assert.Empty(await _servicio.CitasEnDisputaAsync());
    }

    [Fact]
    public async Task El_cliente_no_puede_acusar_antes_de_que_pase_la_hora()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));

        var r = await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);

        Assert.Equal(Fallas.Conflicto, r.Codigo);
        Assert.Equal(EstadoCita.Confirmada, cita.Estado);
        Assert.Equal(FaltaEnCita.Nadie, cita.QuienFalto);
    }

    // ========================================================= el historial y la versión

    /// <summary>
    /// TBL-19 es un historial inmutable: cada transición deja su fila. Si una no la dejara,
    /// habría un cambio de estado del que no quedaría rastro.
    /// </summary>
    [Fact]
    public async Task Cada_transicion_deja_su_fila_en_el_historial()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3), de: _manual);
        await _servicio.ConfirmarAsync(cita.Id, ComoPrestador);
        await _servicio.CancelarAsync(new CancelarCitaCmd(cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", null));

        var tipos = _base.CambiosCita.Where(c => c.CitaId == cita.Id)
            .OrderBy(c => c.OcurridoEn).Select(c => c.Tipo).ToList();

        Assert.Equal(
            new[] { TipoCambio.Creacion, TipoCambio.Confirmacion, TipoCambio.Cancelacion },
            tipos);
        Assert.All(_base.CambiosCita, c => Assert.NotEqual(default, c.OcurridoEn));
    }

    /// <summary>
    /// CC-02. `version` es token de concurrencia en la base, y un token que nadie incrementa
    /// no detecta nada: la comparación siempre coincide.
    /// </summary>
    [Fact]
    public async Task Cada_cambio_sube_la_version_optimista()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3), de: _manual);
        var inicial = cita.Version;

        await _servicio.ConfirmarAsync(cita.Id, ComoPrestador);
        var trasConfirmar = cita.Version;
        await _servicio.CancelarAsync(new CancelarCitaCmd(cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", null));

        Assert.Equal(inicial + 1, trasConfirmar);
        Assert.Equal(inicial + 2, cita.Version);
    }

    /// <summary>
    /// El motivo puede ser privado («operación de mi madre»). Queda en el historial, que ven
    /// las dos partes, pero NO en el registro de auditoría.
    /// </summary>
    [Fact]
    public async Task El_motivo_de_una_cancelacion_no_llega_al_registro_de_auditoria()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(6));

        await _servicio.CancelarAsync(new CancelarCitaCmd(
            cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", "Operación de mi madre"));

        Assert.DoesNotContain(_auditor.Registros,
            a => a.Contexto is not null && a.Contexto.Contains("madre"));
        Assert.Contains("Operación de mi madre",
            _base.CambiosCita.Single(c => c.Tipo == TipoCambio.Cancelacion).Motivo);
    }

    /// <summary>
    /// Las transiciones que NO existen (estados-cita.md, sección 6). Lo que se comprueba es
    /// que un estado terminal sea de verdad terminal.
    /// </summary>
    [Theory]
    [InlineData(EstadoCita.Realizada)]
    [InlineData(EstadoCita.NoAsistio)]
    [InlineData(EstadoCita.Rechazada)]
    [InlineData(EstadoCita.Reprogramada)]
    public async Task Desde_un_estado_terminal_no_se_cancela(EstadoCita terminal)
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        cita.Estado = terminal;

        var r = await _servicio.CancelarAsync(new CancelarCitaCmd(
            cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", null));

        Assert.Equal(Fallas.Conflicto, r.Codigo);
        Assert.Equal(terminal, cita.Estado);
    }

    // ========================================================= A-09: lo que mueve el tiempo

    /// <summary>RN-S4-03 y T5. La solicitada sin respuesta expira y la hora vuelve a estar libre.</summary>
    [Fact]
    public async Task Una_solicitada_sin_respuesta_expira_a_las_24_horas_y_libera_la_hora()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(5), de: _manual);
        _reloj.Avanzar(ServicioAgenda.PlazoDeRespuestaManual + TimeSpan.FromMinutes(1));

        var r = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(1, r.Expiradas);
        Assert.Equal(EstadoCita.Rechazada, cita.Estado);
        Assert.Equal(EstadoBloque.Libre, bloque.Estado);

        // TBL-19: «nulo si lo hizo el Planificador».
        var cambio = _base.CambiosCita.Single(c => c.Tipo == TipoCambio.Rechazo);
        Assert.Null(cambio.RealizadoPor);
        Assert.Contains("24 horas", cambio.Motivo);
    }

    [Fact]
    public async Task Una_solicitada_dentro_de_plazo_no_se_toca()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(5), de: _manual);
        _reloj.Avanzar(TimeSpan.FromHours(23));

        var r = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(0, r.Expiradas);
        Assert.Equal(EstadoCita.Solicitada, cita.Estado);
        Assert.Equal(EstadoBloque.Reservado, bloque.Estado);
    }

    /// <summary>
    /// Mientras el planificador decidía, el prestador pudo confirmar. Vencer algo que ya cambió
    /// sería pisarle la decisión: por eso el estado se vuelve a comprobar DENTRO de la
    /// transacción de cada cita.
    /// </summary>
    [Fact]
    public async Task Una_solicitada_que_el_prestador_confirmo_no_se_expira()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(5), de: _manual);
        await _servicio.ConfirmarAsync(cita.Id, ComoPrestador);
        _reloj.Avanzar(ServicioAgenda.PlazoDeRespuestaManual + TimeSpan.FromHours(1));

        var r = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(0, r.Expiradas);
        Assert.Equal(EstadoCita.Confirmada, cita.Estado);
    }

    /// <summary>
    /// La carrera que la releída de estado existe para cubrir: el planificador armó la lista de
    /// "por expirar" y, antes de llegar a esta cita, el buscador la canceló. Cancelar NO borra
    /// <c>ExpiraEn</c>, así que la cita sigue pareciendo vencida por fecha; lo único que la
    /// protege es volver a mirar el estado DENTRO de su transacción.
    ///
    /// Sin esa releída se escribía un cambio de «rechazo» sobre una cita cancelada: un
    /// historial inmutable que cuenta algo que no ocurrió.
    ///
    /// Se descubrió mutando la guarda y viendo que ninguna prueba secuencial se ponía roja.
    /// </summary>
    [Fact]
    public async Task Si_la_cita_cambio_despues_de_armar_la_lista_no_se_le_escribe_un_rechazo()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(5), de: _manual);
        await _servicio.CancelarAsync(new CancelarCitaCmd(cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", null));
        Assert.NotNull(cita.ExpiraEn);   // el supuesto que hace posible la carrera

        _reloj.Avanzar(ServicioAgenda.PlazoDeRespuestaManual + TimeSpan.FromHours(1));
        _repo.IdsObsoletosPorExpirar = new[] { cita.Id };

        var r = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(0, r.Expiradas);
        Assert.Equal(EstadoCita.Cancelada, cita.Estado);
        Assert.DoesNotContain(_base.CambiosCita, c => c.CitaId == cita.Id && c.Tipo == TipoCambio.Rechazo);
        Assert.Equal(EstadoBloque.Libre, bloque.Estado);
    }

    /// <summary>T8. Es lo que abre la puerta de CS-12: sin ella ninguna cita puede marcarse.</summary>
    [Fact]
    public async Task Cuando_pasa_la_hora_la_cita_confirmada_espera_asistencia()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        _reloj.Avanzar(TimeSpan.FromHours(4));

        var r = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(1, r.PorAsistir);
        Assert.Equal(EstadoCita.PendienteAsistencia, cita.Estado);
        Assert.Equal(EstadoBloque.Reservado, bloque.Estado);   // T8: sigue reservado
    }

    [Fact]
    public async Task Una_cita_cuya_hora_no_ha_terminado_no_pasa_a_pendiente()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        _reloj.Avanzar(TimeSpan.FromMinutes(150));   // 30 min antes de que empiece... aún no termina

        await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(EstadoCita.Confirmada, cita.Estado);
    }

    /// <summary>
    /// El circuito completo que hasta hoy no podía cerrarse: agendar, que pase la hora, que el
    /// planificador la pase a pendiente, y que el prestador marque asistencia. Cada eslabón
    /// estaba probado por separado; juntos faltaba el segundo, y sin él el tercero era
    /// inalcanzable.
    /// </summary>
    [Fact]
    public async Task Despues_de_la_hora_el_prestador_ya_puede_marcar_asistencia_y_el_buscador_resenar()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        Assert.False((await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, true)).Exito);

        _reloj.Avanzar(TimeSpan.FromHours(4));
        await _servicio.AvanzarPorElTiempoAsync();
        var r = await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, asistio: true);

        Assert.True(r.Exito, r.Mensaje);
        Assert.True(await _servicio.CitaRealizadaAsync(_buscador.Id, _prestador.Id));
    }

    /// <summary>
    /// T11. Si el prestador nunca marca, el buscador no puede quedarse sin reseñar por una
    /// omisión que no es suya.
    /// </summary>
    [Fact]
    public async Task A_las_72_horas_sin_marcar_se_asume_realizada_y_el_bloque_vence()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        _reloj.Avanzar(TimeSpan.FromHours(4));
        await _servicio.AvanzarPorElTiempoAsync();
        Assert.Equal(EstadoCita.PendienteAsistencia, cita.Estado);

        _reloj.Avanzar(ServicioAgenda.PlazoParaMarcarAsistencia + TimeSpan.FromMinutes(1));
        var r = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(1, r.Asumidas);
        Assert.Equal(EstadoCita.Realizada, cita.Estado);
        Assert.Equal(EstadoBloque.Vencido, bloque.Estado);
        Assert.True(await _servicio.CitaRealizadaAsync(_buscador.Id, _prestador.Id));
    }

    [Fact]
    public async Task Antes_de_las_72_horas_la_cita_sigue_esperando_asistencia()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        _reloj.Avanzar(TimeSpan.FromHours(4));
        await _servicio.AvanzarPorElTiempoAsync();

        _reloj.Avanzar(TimeSpan.FromHours(60));
        var r = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(0, r.Asumidas);
        Assert.Equal(EstadoCita.PendienteAsistencia, cita.Estado);
    }

    /// <summary>Correrlo dos veces seguidas no repite nada: es lo que hace seguro al planificador.</summary>
    [Fact]
    public async Task Correr_dos_veces_seguidas_no_repite_las_transiciones()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        _reloj.Avanzar(TimeSpan.FromHours(4));

        await _servicio.AvanzarPorElTiempoAsync();
        var segunda = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(new ResumenDeCitas(0, 0, 0), segunda);
        Assert.Single(_base.CambiosCita, c => c.CitaId == cita.Id && c.Tipo == TipoCambio.Asistencia);
    }

    [Fact]
    public async Task Una_cita_cancelada_no_pasa_a_esperar_asistencia()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        await _servicio.CancelarAsync(new CancelarCitaCmd(cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", "motivo"));
        _reloj.Avanzar(TimeSpan.FromHours(4));

        var r = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(0, r.PorAsistir);
        Assert.Equal(EstadoCita.Cancelada, cita.Estado);
    }

    // ========================================================= JQ-1 avisos de cita
    //
    // La cola en memoria solo anota lo que recibe: no filtra, no deduplica y no conoce el índice
    // único de TBL-27. Así, si el servicio encola de más, aquí se ve; el doble no lo tapa.
    // Las claves y la carga van escritas a mano, no armadas con las constantes que vigilan.

    private IReadOnlyList<Notificacion> AvisosDe(Guid citaId) =>
        _avisos.Encoladas.Where(n => n.CitaId == citaId).ToList();

    [Fact]
    public async Task Pedir_una_hora_manual_avisa_al_prestador_y_a_nadie_mas()
    {
        var (cita, _) = await UnaCitaAsync(de: _manual);

        var aviso = Assert.Single(AvisosDe(cita.Id));
        Assert.Equal(TipoNotificacion.CitaSolicitada, aviso.Tipo);
        Assert.Equal(_duenoPrestador.Id, aviso.DestinatarioId);
        Assert.Equal($"cita-solicitada:{cita.Id}", aviso.ClaveIdempotencia);
        Assert.Equal("{\"rol\":\"prestador\"}", aviso.Cuerpo);
        Assert.Equal(CanalNotificacion.Correo, aviso.Canal);
        Assert.Equal(Ahora, aviso.ProgramadaPara);
    }

    [Fact]
    public async Task Agendar_en_modo_automatico_avisa_a_los_dos()
    {
        var (cita, _) = await UnaCitaAsync();

        var avisos = AvisosDe(cita.Id).OrderBy(n => n.ClaveIdempotencia).ToList();
        Assert.Equal(2, avisos.Count);
        Assert.All(avisos, n => Assert.Equal(TipoNotificacion.CitaConfirmada, n.Tipo));

        Assert.Equal($"cita-confirmada:{cita.Id}:buscador", avisos[0].ClaveIdempotencia);
        Assert.Equal(_buscador.Id, avisos[0].DestinatarioId);
        Assert.Equal("{\"rol\":\"buscador\"}", avisos[0].Cuerpo);

        Assert.Equal($"cita-confirmada:{cita.Id}:prestador", avisos[1].ClaveIdempotencia);
        Assert.Equal(_duenoPrestador.Id, avisos[1].DestinatarioId);
        Assert.Equal("{\"rol\":\"prestador\"}", avisos[1].Cuerpo);
    }

    [Fact]
    public async Task Confirmar_avisa_al_buscador()
    {
        var (cita, _) = await UnaCitaAsync(de: _manual);

        await _servicio.ConfirmarAsync(cita.Id, ComoPrestador);

        var aviso = Assert.Single(AvisosDe(cita.Id), n => n.Tipo == TipoNotificacion.CitaConfirmada);
        Assert.Equal(_buscador.Id, aviso.DestinatarioId);
        Assert.Equal($"cita-confirmada:{cita.Id}:buscador", aviso.ClaveIdempotencia);
        Assert.Equal("{\"rol\":\"buscador\"}", aviso.Cuerpo);
    }

    [Fact]
    public async Task Rechazar_avisa_al_buscador()
    {
        var (cita, _) = await UnaCitaAsync(de: _manual);

        await _servicio.RechazarAsync(cita.Id, ComoPrestador, "Ese día estoy en terreno");

        var aviso = Assert.Single(AvisosDe(cita.Id), n => n.Tipo == TipoNotificacion.CitaRechazada);
        Assert.Equal(_buscador.Id, aviso.DestinatarioId);
        Assert.Equal($"cita-rechazada:{cita.Id}", aviso.ClaveIdempotencia);
        // El motivo del prestador NO viaja en la carga: el correo no lleva datos de la otra parte.
        Assert.Equal("{\"rol\":\"buscador\"}", aviso.Cuerpo);
    }

    /// <summary>
    /// Decisión de Joaquín del 13-nov: cuando el planificador rechaza por falta de respuesta, el
    /// buscador también se entera, con la MISMA clave que un rechazo a mano.
    /// </summary>
    [Fact]
    public async Task Si_la_solicitud_expira_el_buscador_recibe_el_aviso_de_rechazo_una_sola_vez()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(5), de: _manual);
        _reloj.Avanzar(ServicioAgenda.PlazoDeRespuestaManual + TimeSpan.FromMinutes(1));

        var primera = await _servicio.AvanzarPorElTiempoAsync();
        await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(1, primera.Expiradas);
        var aviso = Assert.Single(AvisosDe(cita.Id), n => n.Tipo == TipoNotificacion.CitaRechazada);
        Assert.Equal(_buscador.Id, aviso.DestinatarioId);
        Assert.Equal($"cita-rechazada:{cita.Id}", aviso.ClaveIdempotencia);
    }

    /// <summary>Lo que el planificador mueve sin rechazar (pasar a esperar asistencia) no avisa.</summary>
    [Fact]
    public async Task Pasar_a_esperar_asistencia_no_encola_ningun_aviso()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        var antes = AvisosDe(cita.Id).Count;
        _reloj.Avanzar(TimeSpan.FromHours(4));

        await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(antes, AvisosDe(cita.Id).Count);
    }

    [Theory]
    [InlineData(true)]    // cancela el buscador: se entera el prestador
    [InlineData(false)]   // cancela el prestador: se entera el buscador
    public async Task Cancelar_avisa_a_la_otra_parte_y_no_a_quien_cancelo(bool cancelaElBuscador)
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));

        await _servicio.CancelarAsync(new CancelarCitaCmd(
            cita.Id, cancelaElBuscador ? ComoBuscador : ComoPrestador, $"c-{Guid.NewGuid():N}", null));

        var aviso = Assert.Single(AvisosDe(cita.Id), n => n.Tipo == TipoNotificacion.CitaCancelada);
        Assert.Equal($"cita-cancelada:{cita.Id}", aviso.ClaveIdempotencia);
        if (cancelaElBuscador)
        {
            Assert.Equal(_duenoPrestador.Id, aviso.DestinatarioId);
            Assert.Equal("{\"rol\":\"prestador\"}", aviso.Cuerpo);
        }
        else
        {
            Assert.Equal(_buscador.Id, aviso.DestinatarioId);
            Assert.Equal("{\"rol\":\"buscador\"}", aviso.Cuerpo);
        }
    }

    /// <summary>RN-S4-08 y CC-04: el reintento de red no produce un segundo aviso.</summary>
    [Fact]
    public async Task Cancelar_dos_veces_encola_un_solo_aviso()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var clave = $"c-{Guid.NewGuid():N}";

        await _servicio.CancelarAsync(new CancelarCitaCmd(cita.Id, ComoBuscador, clave, null));
        await _servicio.CancelarAsync(new CancelarCitaCmd(cita.Id, ComoBuscador, clave, null));

        Assert.Single(AvisosDe(cita.Id), n => n.Tipo == TipoNotificacion.CitaCancelada);
    }

    [Theory]
    [InlineData(true)]    // mueve el buscador: se entera el prestador
    [InlineData(false)]   // mueve el prestador: se entera el buscador
    public async Task Reprogramar_avisa_a_la_otra_parte_ligado_a_la_cita_nueva(bool mueveElBuscador)
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var nuevo = UnBloque(inicio: Ahora.AddDays(4));

        var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            cita.Id, nuevo.Id, mueveElBuscador ? ComoBuscador : ComoPrestador, $"r-{Guid.NewGuid():N}", null));

        Assert.True(r.Exito, r.Mensaje);
        var nueva = r.Valor!.Id;
        var aviso = Assert.Single(_avisos.Encoladas, n => n.Tipo == TipoNotificacion.CitaReprogramada);
        Assert.Equal(nueva, aviso.CitaId);
        Assert.Equal($"cita-reprogramada:{nueva}", aviso.ClaveIdempotencia);
        Assert.Equal(mueveElBuscador ? _duenoPrestador.Id : _buscador.Id, aviso.DestinatarioId);
        Assert.Equal(mueveElBuscador ? "{\"rol\":\"prestador\"}" : "{\"rol\":\"buscador\"}", aviso.Cuerpo);
    }

    [Fact]
    public async Task Reprogramar_dos_veces_con_la_misma_clave_encola_un_solo_aviso()
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var nuevo = UnBloque(inicio: Ahora.AddDays(4));
        var clave = $"r-{Guid.NewGuid():N}";

        await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(cita.Id, nuevo.Id, ComoBuscador, clave, null));
        await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(cita.Id, nuevo.Id, ComoBuscador, clave, null));

        Assert.Single(_avisos.Encoladas, n => n.Tipo == TipoNotificacion.CitaReprogramada);
    }

    /// <summary>Un caso que falla no avisa nada: ni la confirmación ajena ni la cancelación sin motivo.</summary>
    [Fact]
    public async Task Lo_que_falla_no_encola_ningun_aviso()
    {
        var (manual, _) = await UnaCitaAsync(de: _manual);
        var (tardia, _) = await UnaCitaAsync(inicio: Ahora.AddHours(6));
        var antes = _avisos.Encoladas.Count;

        await _servicio.ConfirmarAsync(manual.Id, ComoBuscador);
        await _servicio.RechazarAsync(manual.Id, ComoDesconocido, null);
        await _servicio.CancelarAsync(new CancelarCitaCmd(tardia.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", null));

        Assert.Equal(antes, _avisos.Encoladas.Count);
    }

    /// <summary>
    /// La cola en memoria no tiene el índice único de TBL-27, así que aquí la barrera es esta: a
    /// lo largo de una vida completa de varias citas, ninguna clave se repite.
    /// </summary>
    [Fact]
    public async Task En_una_vida_completa_ninguna_clave_de_aviso_se_repite()
    {
        var (a, _) = await UnaCitaAsync(inicio: Ahora.AddDays(3), de: _manual);
        await _servicio.ConfirmarAsync(a.Id, ComoPrestador);
        var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            a.Id, UnBloque(inicio: Ahora.AddDays(4), de: _manual).Id, ComoBuscador, $"r-{Guid.NewGuid():N}", null));
        await _servicio.CancelarAsync(new CancelarCitaCmd(r.Valor!.Id, ComoPrestador, $"c-{Guid.NewGuid():N}", null));
        var (b, _) = await UnaCitaAsync(inicio: Ahora.AddDays(5));
        await _servicio.CancelarAsync(new CancelarCitaCmd(b.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", null));

        // a: solicitada, confirmada al buscador, reprogramada al prestador, cancelada al
        // buscador (4). b, automática: confirmada a los dos y cancelada al prestador (3).
        var claves = _avisos.Encoladas.Select(n => n.ClaveIdempotencia).ToList();
        Assert.Equal(7, claves.Count);
        Assert.Equal(claves.Count, claves.Distinct().Count());
    }

    // ========================================================= JQ-3 recordatorios (RN-S4-07)

    private IReadOnlyList<Notificacion> RecordatoriosDe(Guid citaId) =>
        AvisosDe(citaId).Where(n => n.Tipo is TipoNotificacion.Recordatorio24h
            or TipoNotificacion.Recordatorio2h).ToList();

    /// <summary>Lleva el reloj hasta que falte exactamente <paramref name="falta"/> para el bloque.</summary>
    private void FaltandoParaLaHora(BloqueHorario bloque, TimeSpan falta) =>
        _reloj.Avanzar(bloque.InicioEn - falta - _reloj.Ahora);

    [Fact]
    public async Task Faltando_24_horas_se_encola_uno_para_cada_parte_con_su_clave_fija()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(23.75));

        var r = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(2, r.Recordatorios);
        var al = RecordatoriosDe(cita.Id);
        Assert.All(al, n => Assert.Equal(TipoNotificacion.Recordatorio24h, n.Tipo));
        var buscador = Assert.Single(al, n => n.DestinatarioId == _buscador.Id);
        var prestador = Assert.Single(al, n => n.DestinatarioId == _duenoPrestador.Id);
        Assert.Equal($"recordatorio-24h:{cita.Id}:buscador", buscador.ClaveIdempotencia);
        Assert.Equal($"recordatorio-24h:{cita.Id}:prestador", prestador.ClaveIdempotencia);
        Assert.Equal("{\"rol\":\"buscador\"}", buscador.Cuerpo);
        Assert.Equal("{\"rol\":\"prestador\"}", prestador.Cuerpo);
    }

    [Fact]
    public async Task Dos_pasadas_seguidas_no_repiten_el_recordatorio()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(23));

        await _servicio.AvanzarPorElTiempoAsync();
        _reloj.Avanzar(TimeSpan.FromMinutes(15));
        var segunda = await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(0, segunda.Recordatorios);
        Assert.Equal(2, RecordatoriosDe(cita.Id).Count);
    }

    [Fact]
    public async Task Una_cita_con_tiempo_recibe_el_de_24_y_despues_el_de_2_y_nada_mas()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(3));

        FaltandoParaLaHora(bloque, TimeSpan.FromHours(23));
        await _servicio.AvanzarPorElTiempoAsync();
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(6));     // el hueco entre ventanas
        Assert.Equal(0, (await _servicio.AvanzarPorElTiempoAsync()).Recordatorios);
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(1.5));
        await _servicio.AvanzarPorElTiempoAsync();
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(1));
        await _servicio.AvanzarPorElTiempoAsync();

        var al = RecordatoriosDe(cita.Id);
        Assert.Equal(4, al.Count);
        Assert.Equal(2, al.Count(n => n.Tipo == TipoNotificacion.Recordatorio2h));
        Assert.Equal(al.Count, al.Select(n => n.ClaveIdempotencia).Distinct().Count());
    }

    [Fact]
    public async Task Agendada_con_menos_de_24_horas_solo_recibe_el_de_2()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(20));

        // Recien agendada ya esta «dentro de las 24 h», y aun asi no se le manda.
        Assert.Equal(0, (await _servicio.AvanzarPorElTiempoAsync()).Recordatorios);
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(13));
        Assert.Equal(0, (await _servicio.AvanzarPorElTiempoAsync()).Recordatorios);
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(1.75));
        await _servicio.AvanzarPorElTiempoAsync();

        var al = RecordatoriosDe(cita.Id);
        Assert.Equal(2, al.Count);
        Assert.All(al, n => Assert.Equal(TipoNotificacion.Recordatorio2h, n.Tipo));
    }

    /// <summary>
    /// Por los caminos de hoy no se llega aqui: agendar y reprogramar exigen 2 h de anticipacion
    /// a las dos partes. Se fuerza el dato para probar la red, no el camino.
    /// </summary>
    [Fact]
    public async Task Agendada_con_menos_de_2_horas_no_recibe_ninguno()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(1));
        cita.CreadaEn = bloque.InicioEn.AddMinutes(-90);

        FaltandoParaLaHora(bloque, TimeSpan.FromHours(20));
        await _servicio.AvanzarPorElTiempoAsync();
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(1));
        await _servicio.AvanzarPorElTiempoAsync();

        Assert.Empty(RecordatoriosDe(cita.Id));
    }

    [Fact]
    public async Task Una_pasada_atrasada_no_manda_un_recordatorio_que_ya_no_toca()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(3));

        FaltandoParaLaHora(bloque, TimeSpan.FromHours(11));    // la de 24 h ya cerro
        await _servicio.AvanzarPorElTiempoAsync();
        FaltandoParaLaHora(bloque, TimeSpan.FromMinutes(20));  // y la de 2 h tambien
        await _servicio.AvanzarPorElTiempoAsync();

        Assert.Empty(RecordatoriosDe(cita.Id));
    }

    [Fact]
    public async Task Una_solicitada_sin_confirmar_no_recibe_recordatorio()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(30), de: _manual);
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(23.9));   // aun dentro del plazo de respuesta

        await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(EstadoCita.Solicitada, cita.Estado);
        Assert.Empty(RecordatoriosDe(cita.Id));
    }

    [Fact]
    public async Task Cancelar_anula_el_recordatorio_que_esperaba_en_la_cola()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(23));
        await _servicio.AvanzarPorElTiempoAsync();

        var r = await _servicio.CancelarAsync(new CancelarCitaCmd(
            cita.Id, ComoBuscador, $"c-{Guid.NewGuid():N}", null));

        Assert.True(r.Exito, r.Mensaje);
        var al = RecordatoriosDe(cita.Id);
        Assert.Equal(2, al.Count);
        Assert.All(al, n => Assert.Equal(EstadoEnvio.Anulada, n.Estado));
        // Y no vuelven: la pasada siguiente no le encola el de 2 h a una cita cancelada.
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(1));
        await _servicio.AvanzarPorElTiempoAsync();
        Assert.Equal(2, RecordatoriosDe(cita.Id).Count);
        // El aviso de cancelacion no se toca.
        Assert.Equal(EstadoEnvio.Programada,
            Assert.Single(AvisosDe(cita.Id), n => n.Tipo == TipoNotificacion.CitaCancelada).Estado);
    }

    [Fact]
    public async Task Reprogramar_apaga_los_de_la_vieja_y_la_nueva_recibe_los_suyos()
    {
        var (vieja, bloqueViejo) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var bloqueNuevo = UnBloque(inicio: Ahora.AddDays(5));
        FaltandoParaLaHora(bloqueViejo, TimeSpan.FromHours(23));
        await _servicio.AvanzarPorElTiempoAsync();

        var r = await _servicio.ReprogramarAsync(new ReprogramarCitaCmd(
            vieja.Id, bloqueNuevo.Id, ComoBuscador, $"r-{Guid.NewGuid():N}", null));
        Assert.True(r.Exito, r.Mensaje);
        var nueva = r.Valor!.Id;

        Assert.All(RecordatoriosDe(vieja.Id), n => Assert.Equal(EstadoEnvio.Anulada, n.Estado));
        FaltandoParaLaHora(bloqueNuevo, TimeSpan.FromHours(23));
        await _servicio.AvanzarPorElTiempoAsync();

        var deLaNueva = RecordatoriosDe(nueva);
        Assert.Equal(2, deLaNueva.Count);
        Assert.All(deLaNueva, n =>
        {
            Assert.Equal(EstadoEnvio.Programada, n.Estado);
            Assert.StartsWith($"recordatorio-24h:{nueva}:", n.ClaveIdempotencia);
        });
        Assert.Equal(2, RecordatoriosDe(vieja.Id).Count);   // la vieja no gano ninguno
    }

    [Fact]
    public async Task Un_recordatorio_no_toca_el_estado_ni_la_version_de_la_cita()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddDays(3));
        var version = cita.Version;
        var cambios = _base.CambiosCita.Count;
        FaltandoParaLaHora(bloque, TimeSpan.FromHours(23));

        await _servicio.AvanzarPorElTiempoAsync();

        Assert.Equal(EstadoCita.Confirmada, cita.Estado);
        Assert.Equal(version, cita.Version);
        Assert.Equal(cambios, _base.CambiosCita.Count);
    }

    // ================================================= ventana de acusación (spec 3.1)

    /// <summary>
    /// El caso que cierra el hueco: la cita ya pasó a `realizada` (72 h sin marcar) y el
    /// buscador reporta, dentro de 7 días desde la hora de fin, que el prestador no llegó.
    /// </summary>
    [Fact]
    public async Task El_buscador_puede_reportar_que_el_prestador_no_llego_despues_de_realizada()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.Realizada;
        _reloj.Avanzar(bloque.FinEn.AddDays(2) - _reloj.Ahora);

        var r = await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(EstadoCita.NoAsistio, cita.Estado);
        Assert.Equal(FaltaEnCita.Prestador, cita.QuienFalto);
    }

    /// <summary>Al día 8 la ventana ya cerró: la cita queda realizada y la acusación se rechaza.</summary>
    [Fact]
    public async Task Pasados_7_dias_el_buscador_ya_no_puede_reportar_y_la_cita_sigue_realizada()
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.Realizada;
        _reloj.Avanzar(bloque.FinEn.AddDays(7).AddMinutes(1) - _reloj.Ahora);

        var r = await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);

        Assert.False(r.Exito);
        Assert.Equal(EstadoCita.Realizada, cita.Estado);
        Assert.Equal(FaltaEnCita.Nadie, cita.QuienFalto);
    }

    // ================================================= confirmar, reportar y responder (24-dic-2026)

    private async Task<Cita> UnaRealizadaAsync(double diasDesdeElFin)
    {
        var (cita, bloque) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = EstadoCita.Realizada;
        _reloj.Avanzar(bloque.FinEn.AddDays(diasDesdeElFin) - _reloj.Ahora);
        return cita;
    }

    [Fact]
    public async Task Confirmar_el_servicio_deja_constancia_una_vez_y_cierra_el_reporte()
    {
        var cita = await UnaRealizadaAsync(1);

        var r = await _servicio.ConfirmarServicioAsync(cita.Id, ComoBuscador);
        await _servicio.ConfirmarServicioAsync(cita.Id, ComoBuscador);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Null(r.Valor!.ReportarHasta);
        Assert.Equal(EstadoCita.Realizada, cita.Estado);
        Assert.Single(_base.CambiosCita, c => c.CitaId == cita.Id && c.Tipo == TipoCambio.ServicioConfirmado);

        var reporte = await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);
        Assert.Equal(Fallas.Conflicto, reporte.Codigo);
        Assert.Equal(EstadoCita.Realizada, cita.Estado);
    }

    /// <summary>La defensa de CU-16: agendar y confirmarse solo no puede fabricar una reseña.</summary>
    [Theory]
    [InlineData(EstadoCita.Confirmada)]
    [InlineData(EstadoCita.PendienteAsistencia)]
    [InlineData(EstadoCita.NoAsistio)]
    [InlineData(EstadoCita.Cancelada)]
    public async Task No_se_confirma_el_servicio_de_una_cita_que_no_esta_realizada(EstadoCita estado)
    {
        var (cita, _) = await UnaCitaAsync(inicio: Ahora.AddHours(3));
        cita.Estado = estado;

        var r = await _servicio.ConfirmarServicioAsync(cita.Id, ComoBuscador);

        Assert.Equal(Fallas.Conflicto, r.Codigo);
        Assert.False(cita.ServicioConfirmado);
    }

    [Fact]
    public async Task Ni_el_prestador_ni_un_desconocido_confirman_el_servicio()
    {
        var cita = await UnaRealizadaAsync(1);

        Assert.Equal(Fallas.NoEncontrado, (await _servicio.ConfirmarServicioAsync(cita.Id, ComoPrestador)).Codigo);
        Assert.Equal(Fallas.NoEncontrado, (await _servicio.ConfirmarServicioAsync(cita.Id, ComoDesconocido)).Codigo);
        Assert.False(cita.ServicioConfirmado);
    }

    [Fact]
    public async Task Reportar_que_no_llego_avisa_una_sola_vez_al_prestador()
    {
        var cita = await UnaRealizadaAsync(1);

        await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);
        await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);

        var aviso = Assert.Single(_avisos.Encoladas, n => n.Tipo == TipoNotificacion.FaltaReportada);
        Assert.Equal(_duenoPrestador.Id, aviso.DestinatarioId);
        Assert.Equal($"falta-reportada:{cita.Id}", aviso.ClaveIdempotencia);
    }

    /// <summary>Los 7 días van escritos a mano y se cuentan desde el reporte, no desde la cita.</summary>
    [Theory]
    [InlineData(true)]     // «sí fui»
    [InlineData(false)]    // «faltó el cliente»
    public async Task El_prestador_responde_hasta_7_dias_despues_del_reporte_y_la_cita_queda_en_disputa(bool asistio)
    {
        var cita = await UnaRealizadaAsync(6);
        var reporte = await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);
        Assert.Equal(_reloj.Ahora.AddDays(7), reporte.Valor!.ResponderHasta);
        _reloj.Avanzar(TimeSpan.FromDays(7));

        var r = await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, asistio);

        Assert.True(r.Exito, r.Mensaje);
        Assert.Equal(EstadoCita.NoAsistio, cita.Estado);
        Assert.Equal(FaltaEnCita.Discrepancia, cita.QuienFalto);
        Assert.Null(r.Valor!.ResponderHasta);
    }

    /// <summary>Repetir el reporte a mitad de camino no le regala más plazo al prestador.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Pasados_7_dias_del_reporte_el_prestador_ya_no_puede_responder(bool asistio)
    {
        var cita = await UnaRealizadaAsync(1);
        await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);
        _reloj.Avanzar(TimeSpan.FromDays(3));
        await _servicio.AcusarAusenciaDelPrestadorAsync(cita.Id, ComoBuscador);
        _reloj.Avanzar(TimeSpan.FromDays(4) + TimeSpan.FromMinutes(1));

        var r = await _servicio.RegistrarAsistenciaAsync(cita.Id, ComoPrestador, asistio);

        Assert.Equal(Fallas.Conflicto, r.Codigo);
        Assert.Equal(FaltaEnCita.Prestador, cita.QuienFalto);
    }
}
