using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Zass.Aplicacion.Agenda;
using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;
using Zass.Dominio.Suscripciones;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// MOD-11 por HTTP, contra la API entera y la base real: sesión, CSRF, Idempotency-Key, los códigos de
/// estado, el rol de moderador y, sobre todo, los BYTES de lo que sale hacia fuera. Lo público no puede
/// filtrar quién escribió una reseña, y eso solo se comprueba leyendo la respuesta cruda.
/// </summary>
public class ResenasApiPruebas : IAsyncLifetime
{
    private const string Contrasena = "contrasena-larga-1";
    private const string Texto = "Excelente atención, llegaron puntuales y explicaron todo con claridad.";

    private readonly Aplicacion _app = new();
    private readonly List<string> _correos = new();

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        using (var ctx = ContextoDePrueba.Crear())
        {
            foreach (var correo in _correos)
            {
                var u = await ctx.Usuarios.FirstOrDefaultAsync(x => x.Correo == correo);
                if (u is null) continue;
                await ctx.Auditoria.Where(a => a.ActorId == u.Id || a.EntidadId == u.Id).ExecuteDeleteAsync();
                await ctx.Usuarios.Where(x => x.Id == u.Id).ExecuteDeleteAsync();    // el resto cae en cascada
            }
        }
        _app.Dispose();
    }

    /// <summary>Una persona con su propio cliente y sus propias cookies.</summary>
    private sealed class Persona
    {
        public required HttpClient Http { get; init; }
        public required string Correo { get; init; }
        public Guid UsuarioId { get; set; }
        public Guid? PerfilId { get; set; }
        public string? Slug { get; set; }

        public async Task<string> CsrfAsync()
        {
            var r = await Http.GetAsync("/api/auth/csrf");
            r.EnsureSuccessStatusCode();
            return (await r.Content.ReadFromJsonAsync<JsonDocument>())!.RootElement.GetProperty("token").GetString()!;
        }

        public async Task<HttpResponseMessage> EnviarAsync(
            HttpMethod metodo, string ruta, object? cuerpo = null, string? clave = null, bool conCsrf = true)
        {
            var p = new HttpRequestMessage(metodo, ruta);
            if (conCsrf) p.Headers.Add("X-CSRF-Token", await CsrfAsync());
            if (clave is not null) p.Headers.Add("Idempotency-Key", clave);
            if (cuerpo is not null)
                p.Content = new StringContent(JsonSerializer.Serialize(cuerpo), Encoding.UTF8, "application/json");
            return await Http.SendAsync(p);
        }
    }

    private HttpClient NuevoCliente() => _app.CreateClient(new WebApplicationFactoryClientOptions
    {
        HandleCookies = true, AllowAutoRedirect = false, BaseAddress = new Uri("https://localhost"),
    });

    private Persona Visitante() => new() { Http = NuevoCliente(), Correo = "" };

    private async Task<Persona> UnaPersonaAsync(string rol, bool tambienModerador = false, bool publicado = false)
    {
        var correo = $"api-res-{Guid.NewGuid():N}@zass.local";
        _correos.Add(correo);
        var p = new Persona { Http = NuevoCliente(), Correo = correo };

        var alta = await p.Http.PostAsJsonAsync("/api/auth/registro", new
        {
            tipo = "particular", apellido = "Prueba", rut = DatosDeRegistro.Rut(), telefono = "+56 9 1234 5678", mayorDeEdad = true, correo, contrasena = Contrasena, nombre = "Persona de prueba", rol,
        });
        Assert.Equal(HttpStatusCode.Created, alta.StatusCode);

        using (var ctx = ContextoDePrueba.Crear())
        {
            var usuario = await ctx.Usuarios.SingleAsync(u => u.Correo == correo);
            p.UsuarioId = usuario.Id;
            var aviso = await ctx.Notificaciones
                .Where(n => n.DestinatarioId == usuario.Id && n.Tipo == TipoNotificacion.CorreoVerificacion)
                .OrderByDescending(n => n.ProgramadaPara).FirstAsync();
            // El cuerpo del aviso es una carga estructurada desde que el correo se envia de
            // verdad (agente/correo): partirlo por espacios daba un token falso y el verificar 404.
            var token = Zass.Aplicacion.Puertos.CargaDeAviso.LeerToken(aviso.Cuerpo)!;
            var v = await p.Http.PostAsJsonAsync("/api/auth/correo/verificar", new { token });
            Assert.Equal(HttpStatusCode.NoContent, v.StatusCode);

            if (tambienModerador)
            {
                // El rol interno no se pide al registrarse (API-08 lo rechaza): se asigna en la base.
                ctx.UsuarioRoles.Add(new UsuarioRol
                {
                    UsuarioId = usuario.Id,
                    RolId = (await ctx.Roles.SingleAsync(r => r.Codigo == "moderador")).Id,
                });
                await ctx.SaveChangesAsync();
            }

            if (publicado)
            {
                var perfil = await ctx.PerfilesPrestador.SingleAsync(x => x.UsuarioId == usuario.Id);
                perfil.Estado = EstadoPerfil.Publicado;
                perfil.PublicadoEn = DateTime.UtcNow;
                perfil.RubroId = 1;
                await ctx.SaveChangesAsync();
                p.PerfilId = perfil.Id;
                p.Slug = perfil.Slug;
            }
        }

        // La sesión se abre DESPUÉS de asignar roles: los roles viajan en la cookie.
        var entrada = await MfaDePrueba.EntrarAsync(p.Http, correo, Contrasena);
        Assert.Equal(HttpStatusCode.OK, entrada.StatusCode);
        return p;
    }

    private static async Task EnvejecerContactoAsync(Guid contactoId, TimeSpan hace)
    {
        using var ctx = ContextoDePrueba.Crear();
        await ctx.Contactos.Where(c => c.Id == contactoId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.OcurridoEn, DateTime.UtcNow - hace));
    }

    private static async Task<Guid> IdAsync(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonDocument>())!.RootElement.GetProperty("id").GetGuid();

    private async Task<(Persona Autor, Persona Prestador, Guid ContactoId)> ConContactoMaduroAsync()
    {
        var prestador = await UnaPersonaAsync("prestador", publicado: true);
        var autor = await UnaPersonaAsync("buscador");
        var c = await autor.EnviarAsync(HttpMethod.Post, "/api/contactos",
            new { perfilId = prestador.PerfilId, origen = "Ficha", canal = "Whatsapp" });
        Assert.Equal(HttpStatusCode.OK, c.StatusCode);
        var id = await IdAsync(c);
        await EnvejecerContactoAsync(id, TimeSpan.FromDays(8));
        return (autor, prestador, id);
    }

    private static object CuerpoResena(Guid contactoId, int cal = 5, string? texto = null, bool? enviarIgual = null) =>
        new { contactoId, calificacion = cal, comentario = texto ?? Texto, aspectos = new[] { "puntualidad" }, enviarIgual };

    private async Task<Guid> PublicadaAsync(Persona autor, Guid contactoId, int cal = 5)
    {
        var r = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId, cal), Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await IdAsync(r);
    }

    /// <summary>
    /// Liga una cita REALIZADA al contacto que ya existe. Se arma en la base y no por HTTP a
    /// propósito: API-46 rechaza el origen «cita» desde fuera (la cita es de MOD-06), y lo que hay
    /// que ejercitar aquí es la rama `contacto.cita_id IS NOT NULL` de la consulta de verdad, que
    /// el doble en memoria solo puede imitar a mano.
    /// </summary>
    private static async Task<Guid> ConCitaRealizadaAsync(Guid contactoId, int diasDesdeElFin = 9)
    {
        using var ctx = ContextoDePrueba.Crear();
        var contacto = await ctx.Contactos.SingleAsync(c => c.Id == contactoId);
        var oferta = new PrestadorServicio
        {
            PerfilPrestadorId = contacto.PerfilPrestadorId, ServicioId = 101,
        };
        var disp = new Disponibilidad
        {
            PerfilPrestadorId = contacto.PerfilPrestadorId, PrestadorServicioId = oferta.Id,
            DiaSemana = 1, HoraInicio = new TimeOnly(9, 0), HoraFin = new TimeOnly(12, 0),
            VigenteDesde = DateOnly.FromDateTime(DateTime.UtcNow),
        };
        var inicio = DateTime.UtcNow.AddDays(-diasDesdeElFin);
        var bloque = new BloqueHorario
        {
            DisponibilidadId = disp.Id, PerfilPrestadorId = contacto.PerfilPrestadorId,
            PrestadorServicioId = oferta.Id, InicioEn = inicio, FinEn = inicio.AddMinutes(30),
            Estado = EstadoBloque.Reservado,
        };
        var cita = new Cita
        {
            BloqueHorarioId = bloque.Id, BuscadorId = contacto.BuscadorId,
            PrestadorServicioId = oferta.Id, PerfilPrestadorId = contacto.PerfilPrestadorId,
            Estado = EstadoCita.Realizada, Codigo = Cita.GenerarCodigo(),
        };
        contacto.CitaId = cita.Id;
        ctx.AddRange(oferta, disp, bloque, cita);
        await ctx.SaveChangesAsync();
        return cita.Id;
    }

    // ------------------------------------------------------------- la vía «cita realizada», entera

    // A diferencia de `ConCitaRealizadaAsync`, aquí nadie escribe el contacto a mano: lo crea la
    // agenda al agendar (Origen = Cita, ServicioAgenda paso 11), que es el único camino que existe
    // en producción. Tampoco se construye `ServicioAgenda` con `new`: lo que haga falta se pide al
    // contenedor de la API, para que un parámetro nuevo en su constructor no rompa estas pruebas.

    /// <summary>
    /// Un prestador publicado, con una oferta automática, suscripción vigente y dos horas libres
    /// mañana: la segunda sirve para reprogramar.
    /// </summary>
    private async Task<(Persona Prestador, Guid Bloque, Guid OtroBloque)> UnPrestadorConHorasAsync()
    {
        var prestador = await UnaPersonaAsync("prestador", publicado: true);
        var perfil = prestador.PerfilId!.Value;
        var ahora = DateTime.UtcNow;
        // Hora fija del día siguiente: con `ahora + 1 día` la regla podría cruzar la medianoche.
        var manana = ahora.Date.AddDays(1).AddHours(15);

        using var ctx = ContextoDePrueba.Crear();
        var oferta = new PrestadorServicio
        {
            PerfilPrestadorId = perfil, ServicioId = 101,
            DuracionMinutos = 30, ModoAgenda = ModoAgenda.Automatico, Activo = true,
        };
        var plan = await ctx.Planes.FirstAsync(p => p.Codigo == "prueba");
        var suscripcion = new Suscripcion
        {
            PerfilPrestadorId = perfil, PlanId = plan.Id, Estado = EstadoSuscripcion.Activa,
            IniciaEn = ahora.AddDays(-2), VigenteHasta = ahora.AddDays(28),
        };
        var regla = new Disponibilidad
        {
            PerfilPrestadorId = perfil, PrestadorServicioId = oferta.Id,
            DiaSemana = (short)(((int)manana.DayOfWeek + 6) % 7 + 1),
            HoraInicio = TimeOnly.FromDateTime(manana), HoraFin = TimeOnly.FromDateTime(manana).AddMinutes(60),
            DuracionBloqueMin = 30, VigenteDesde = DateOnly.FromDateTime(manana),
        };
        var uno = new BloqueHorario
        {
            DisponibilidadId = regla.Id, PerfilPrestadorId = perfil, PrestadorServicioId = oferta.Id,
            InicioEn = manana, FinEn = manana.AddMinutes(30), Estado = EstadoBloque.Libre,
        };
        var otro = new BloqueHorario
        {
            DisponibilidadId = regla.Id, PerfilPrestadorId = perfil, PrestadorServicioId = oferta.Id,
            InicioEn = manana.AddMinutes(30), FinEn = manana.AddMinutes(60), Estado = EstadoBloque.Libre,
        };
        ctx.AddRange(oferta, suscripcion, regla, uno, otro);
        await ctx.SaveChangesAsync();
        return (prestador, uno.Id, otro.Id);
    }

    /// <summary>API-36, como lo hace la pantalla: CSRF y clave de idempotencia.</summary>
    private static async Task<Guid> AgendarAsync(Persona buscador, Guid bloqueId)
    {
        var r = await buscador.EnviarAsync(HttpMethod.Post, "/api/citas",
            new { bloqueId, notaBuscador = (string?)null }, $"agendar-{Guid.NewGuid():N}");
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return await IdAsync(r);
    }

    /// <summary>
    /// Spec 3.2: la ventana de 7 días se mide desde la hora de fin. PasarLaHoraAsync deja la cita
    /// con fin hace 2 horas, así que la ventana seguiría abierta. Esto la cierra como si la cita
    /// hubiera terminado hace 9 días, sin tocar su estado.
    /// </summary>
    private static async Task RetrasarVentanaAsync(Guid citaId)
    {
        using var ctx = ContextoDePrueba.Crear();
        var bloque = await ctx.Citas.Where(c => c.Id == citaId).Select(c => c.BloqueHorarioId).SingleAsync();
        var inicio = DateTime.UtcNow.AddDays(-9);
        await ctx.Bloques.Where(b => b.Id == bloque).ExecuteUpdateAsync(s => s
            .SetProperty(b => b.InicioEn, inicio)
            .SetProperty(b => b.FinEn, inicio.AddMinutes(30)));
    }

    /// <summary>
    /// Que pase la hora de la cita: se corre su bloque al pasado y se ejecuta la pasada del
    /// tiempo de la agenda tal como la registra la API. La cita queda `PendienteAsistencia`.
    /// </summary>
    private async Task PasarLaHoraAsync(Guid citaId)
    {
        using (var ctx = ContextoDePrueba.Crear())
        {
            var bloque = await ctx.Citas.Where(c => c.Id == citaId).Select(c => c.BloqueHorarioId).SingleAsync();
            var inicio = DateTime.UtcNow.AddHours(-2);
            await ctx.Bloques.Where(b => b.Id == bloque).ExecuteUpdateAsync(s => s
                .SetProperty(b => b.InicioEn, inicio)
                .SetProperty(b => b.FinEn, inicio.AddMinutes(30)));
        }

        using (var ambito = _app.Services.CreateScope())
            await ambito.ServiceProvider.GetRequiredService<IServicioAgenda>().AvanzarPorElTiempoAsync();

        using var leer = ContextoDePrueba.Crear();
        Assert.Equal(EstadoCita.PendienteAsistencia,
            await leer.Citas.Where(c => c.Id == citaId).Select(c => c.Estado).SingleAsync());
    }

    /// <summary>API-42: el prestador dice que el cliente vino.</summary>
    private static async Task MarcarAsistenciaAsync(Persona prestador, Guid citaId)
    {
        var r = await prestador.EnviarAsync(HttpMethod.Post, $"/api/citas/{citaId}/asistencia", new { asistio = true });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }

    /// <summary>API-47 y después API-48, con el contacto que la propia elegibilidad ofrece.</summary>
    private async Task<(Guid ResenaId, Guid ContactoId)> ResenarComoElegibleAsync(Persona autor, Persona prestador)
    {
        var e = (await autor.Http.GetFromJsonAsync<JsonDocument>(
            $"/api/mi/elegibilidad?perfilId={prestador.PerfilId}"))!.RootElement;
        Assert.True(e.GetProperty("elegible").GetBoolean(), e.GetRawText());
        var contactoId = e.GetProperty("contactoId").GetGuid();
        return (await PublicadaAsync(autor, contactoId), contactoId);
    }

    /// <summary>Lo público y lo propio dicen «Cita», y ninguno de los dos lleva qué cita ni qué contacto.</summary>
    private async Task SaleComoCitaSinIdentificadoresAsync(
        Persona autor, Persona prestador, Guid contactoId, params Guid[] citas)
    {
        var publico = await (await Visitante().Http.GetAsync($"/api/prestadores/{prestador.Slug}/resenas"))
            .Content.ReadAsStringAsync();
        var mias = await (await autor.Http.GetAsync("/api/mi/resenas")).Content.ReadAsStringAsync();

        Assert.Contains("\"origen\":\"Cita\"", publico);
        Assert.Contains("\"origen\":\"Cita\"", mias);
        Assert.DoesNotContain("\"origen\":\"Directo\"", publico);
        SinIdentidad(publico, autor, contactoId);
        foreach (var crudo in new[] { publico, mias })
        {
            Assert.DoesNotContain(contactoId.ToString(), crudo, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("citaId", crudo, StringComparison.OrdinalIgnoreCase);
            foreach (var cita in citas)
                Assert.DoesNotContain(cita.ToString(), crudo, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Tanda B, «Listo cuando» 1 y 2, por el único camino que existe en producción: agendar por
    /// HTTP, que pase la hora, que el prestador marque la asistencia, reseñar con lo que ofrece la
    /// elegibilidad, y leer los BYTES de lo público y de «mis reseñas».
    /// </summary>
    [Fact]
    public async Task La_cita_realizada_se_resena_y_sale_como_Cita_por_el_camino_real()
    {
        var (prestador, bloque, _) = await UnPrestadorConHorasAsync();
        var autor = await UnaPersonaAsync("buscador");

        var cita = await AgendarAsync(autor, bloque);
        await PasarLaHoraAsync(cita);
        await RetrasarVentanaAsync(cita);
        await MarcarAsistenciaAsync(prestador, cita);
        var (_, contactoId) = await ResenarComoElegibleAsync(autor, prestador);

        // El contacto con el que se publicó es el que creó la agenda, no uno de la ficha.
        using (var ctx = ContextoDePrueba.Crear())
        {
            var contacto = await ctx.Contactos.AsNoTracking().SingleAsync(c => c.Id == contactoId);
            Assert.Equal(cita, contacto.CitaId);
            Assert.Equal(OrigenContacto.Cita, contacto.Origen);
        }
        await SaleComoCitaSinIdentificadoresAsync(autor, prestador, contactoId, cita);
    }

    /// <summary>
    /// 24-dic-2026, contra la base y por HTTP: el historial se carga de verdad en la elegibilidad.
    /// La cita terminó hace minutos: sin confirmar espera; confirmada, se reseña ya.
    /// </summary>
    [Fact]
    public async Task Confirmar_el_servicio_permite_resenar_sin_esperar_los_7_dias()
    {
        var (prestador, bloque, _) = await UnPrestadorConHorasAsync();
        var autor = await UnaPersonaAsync("buscador");
        var cita = await AgendarAsync(autor, bloque);
        await PasarLaHoraAsync(cita);

        var antes = await autor.EnviarAsync(HttpMethod.Post, $"/api/citas/{cita}/servicio-confirmado");
        Assert.Equal(HttpStatusCode.Conflict, antes.StatusCode);     // todavía nadie marcó la asistencia

        await MarcarAsistenciaAsync(prestador, cita);
        var ajeno = await prestador.EnviarAsync(HttpMethod.Post, $"/api/citas/{cita}/servicio-confirmado");
        Assert.Equal(HttpStatusCode.NotFound, ajeno.StatusCode);
        var espera = (await autor.Http.GetFromJsonAsync<JsonDocument>(
            $"/api/mi/elegibilidad?perfilId={prestador.PerfilId}"))!.RootElement;
        Assert.False(espera.GetProperty("elegible").GetBoolean());

        var confirmar = await autor.EnviarAsync(HttpMethod.Post, $"/api/citas/{cita}/servicio-confirmado");
        Assert.Equal(HttpStatusCode.OK, confirmar.StatusCode);

        await ResenarComoElegibleAsync(autor, prestador);
        var reporte = await autor.EnviarAsync(HttpMethod.Post, $"/api/citas/{cita}/no-asistio-el-prestador");
        Assert.Equal(HttpStatusCode.Conflict, reporte.StatusCode);
    }

    /// <summary>El plazo del prestador sale del historial guardado, no de la cita en memoria.</summary>
    [Fact]
    public async Task El_prestador_reportado_recibe_el_aviso_y_responde_solo_dentro_del_plazo()
    {
        var (prestador, bloque, otroBloque) = await UnPrestadorConHorasAsync();
        var autor = await UnaPersonaAsync("buscador");
        var aTiempo = await AgendarAsync(autor, bloque);
        var tarde = await AgendarAsync(autor, otroBloque);
        foreach (var cita in new[] { aTiempo, tarde })
        {
            await PasarLaHoraAsync(cita);
            var r = await autor.EnviarAsync(HttpMethod.Post, $"/api/citas/{cita}/no-asistio-el-prestador");
            Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        }

        // Con los dos reportes recién hechos no se reseña nada: el prestador puede responder.
        var espera = (await autor.Http.GetFromJsonAsync<JsonDocument>(
            $"/api/mi/elegibilidad?perfilId={prestador.PerfilId}"))!.RootElement;
        Assert.False(espera.GetProperty("elegible").GetBoolean());
        Assert.Equal("EsperandoRespuestaDelPrestador", espera.GetProperty("motivo").GetString());

        using (var ctx = ContextoDePrueba.Crear())
        {
            Assert.Equal(2, await ctx.Notificaciones.CountAsync(n => n.DestinatarioId == prestador.UsuarioId
                && n.Tipo == TipoNotificacion.FaltaReportada && n.Canal == CanalNotificacion.Correo));
            var viejo = DateTime.UtcNow.AddDays(-7).AddMinutes(-1);
            await ctx.CambiosCita.Where(c => c.CitaId == tarde && c.EstadoNuevo == EstadoCita.NoAsistio)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.OcurridoEn, viejo));
        }

        var bien = await prestador.EnviarAsync(HttpMethod.Post, $"/api/citas/{aTiempo}/asistencia", new { asistio = true });
        var mal = await prestador.EnviarAsync(HttpMethod.Post, $"/api/citas/{tarde}/asistencia", new { asistio = true });

        Assert.Equal(HttpStatusCode.OK, bien.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, mal.StatusCode);
        using var leer = ContextoDePrueba.Crear();
        Assert.Equal(FaltaEnCita.Discrepancia, (await leer.Citas.SingleAsync(c => c.Id == aTiempo)).QuienFalto);
        Assert.Equal(FaltaEnCita.Prestador, (await leer.Citas.SingleAsync(c => c.Id == tarde)).QuienFalto);

        // Se reseña el plantón que él dejó sin responder, no el que quedó en disputa.
        var (resenaId, contactoId) = await ResenarComoElegibleAsync(autor, prestador);
        Assert.Equal(tarde, (await leer.Contactos.SingleAsync(c => c.Id == contactoId)).CitaId);
        Assert.Equal(TipoResena.Inasistencia, (await leer.Resenas.SingleAsync(r => r.Id == resenaId)).Tipo);
    }

    /// <summary>
    /// RN-S4-05 llevado hasta la reseña: el contacto apunta a la PRIMERA cita de la cadena, que
    /// queda `Reprogramada`; la que se atiende es la segunda. La reseña tiene que salir igual
    /// como «Cita», y sin filtrar ninguna de las dos.
    /// </summary>
    [Fact]
    public async Task Una_cita_reprogramada_y_despues_realizada_se_resena_como_Cita()
    {
        var (prestador, bloque, otroBloque) = await UnPrestadorConHorasAsync();
        var autor = await UnaPersonaAsync("buscador");

        var primera = await AgendarAsync(autor, bloque);
        var mover = await autor.EnviarAsync(HttpMethod.Post, $"/api/citas/{primera}/reprogramar",
            new { bloqueNuevoId = otroBloque, motivo = (string?)null }, $"reprogramar-{Guid.NewGuid():N}");
        Assert.Equal(HttpStatusCode.Created, mover.StatusCode);
        var segunda = await IdAsync(mover);

        await PasarLaHoraAsync(segunda);
        await RetrasarVentanaAsync(segunda);
        await MarcarAsistenciaAsync(prestador, segunda);
        var (_, contactoId) = await ResenarComoElegibleAsync(autor, prestador);

        await SaleComoCitaSinIdentificadoresAsync(autor, prestador, contactoId, primera, segunda);
    }

    /// <summary>
    /// Tanda B, «Listo cuando» 4: la ventana de edición de 72 h (CS-16) vale igual para una
    /// reseña que nació de una cita. Las 72 h van escritas a mano, no sacadas de la constante.
    /// </summary>
    [Fact]
    public async Task Una_resena_de_cita_se_edita_dentro_de_las_72_horas_y_no_despues()
    {
        var (prestador, bloque, _) = await UnPrestadorConHorasAsync();
        var autor = await UnaPersonaAsync("buscador");
        var cita = await AgendarAsync(autor, bloque);
        await PasarLaHoraAsync(cita);
        await RetrasarVentanaAsync(cita);
        await MarcarAsistenciaAsync(prestador, cita);
        var (id, _) = await ResenarComoElegibleAsync(autor, prestador);

        using (var ctx = ContextoDePrueba.Crear())
        {
            var r = await ctx.Resenas.AsNoTracking().SingleAsync(x => x.Id == id);
            Assert.Equal(TimeSpan.FromHours(72), r.EditableHasta - r.PublicadaEn);
        }

        var dentro = await autor.EnviarAsync(HttpMethod.Put, $"/api/resenas/{id}",
            new { calificacion = 4, comentario = "Lo pensé mejor: muy bien, aunque llegaron un poco tarde." });
        Assert.Equal(HttpStatusCode.OK, dentro.StatusCode);

        using (var ctx = ContextoDePrueba.Crear())
            await ctx.Resenas.Where(r => r.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.EditableHasta, DateTime.UtcNow.AddMinutes(-1)));

        var fuera = await autor.EnviarAsync(HttpMethod.Put, $"/api/resenas/{id}",
            new { calificacion = 1, comentario = "Ya pasó el plazo pero quiero cambiarla igual." });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, fuera.StatusCode);
    }

    // ------------------------------------------------------------- sesión, CSRF, clave

    [Theory]
    [InlineData("POST", "/api/contactos")]
    [InlineData("GET", "/api/mi/elegibilidad?perfilId=00000000-0000-0000-0000-000000000001")]
    [InlineData("GET", "/api/mi/resenas")]
    [InlineData("POST", "/api/resenas")]
    [InlineData("PUT", "/api/resenas/00000000-0000-0000-0000-000000000001")]
    [InlineData("POST", "/api/resenas/00000000-0000-0000-0000-000000000001/respuesta")]
    [InlineData("POST", "/api/resenas/00000000-0000-0000-0000-000000000001/reporte")]
    [InlineData("GET", "/api/interno/reportes/cola")]
    [InlineData("POST", "/api/interno/reportes/00000000-0000-0000-0000-000000000001/resolver")]
    public async Task Sin_sesion_todo_responde_401(string metodo, string ruta)
    {
        var v = Visitante();

        var r = await v.EnviarAsync(new HttpMethod(metodo), ruta, metodo == "GET" ? null : new { }, conCsrf: false);

        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Publicar_sin_token_csrf_responde_403()
    {
        var (autor, _, contactoId) = await ConContactoMaduroAsync();

        var r = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId), "k", conCsrf: false);

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task Publicar_sin_la_cabecera_Idempotency_Key_responde_400_y_no_crea_nada()
    {
        var (autor, _, contactoId) = await ConContactoMaduroAsync();

        var r = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId), clave: null);

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        using var ctx = ContextoDePrueba.Crear();
        Assert.False(await ctx.Resenas.AnyAsync(x => x.ContactoId == contactoId));
    }

    [Fact]
    public async Task Un_prestador_sin_cuenta_de_buscador_no_puede_registrar_contactos_ni_reseñar()
    {
        var prestador = await UnaPersonaAsync("prestador", publicado: true);
        var otro = await UnaPersonaAsync("prestador", publicado: true);

        var r = await prestador.EnviarAsync(HttpMethod.Post, "/api/contactos",
            new { perfilId = otro.PerfilId, origen = "Ficha", canal = "Telefono" });

        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    // ------------------------------------------------------------- el camino completo

    [Fact]
    public async Task Contactar_esperar_reseñar_responder_y_leer_el_camino_completo_de_CU_16_y_CU_17()
    {
        var prestador = await UnaPersonaAsync("prestador", publicado: true);
        var autor = await UnaPersonaAsync("buscador");

        // API-46: contacto desde la ficha.
        var contacto = await autor.EnviarAsync(HttpMethod.Post, "/api/contactos",
            new { perfilId = prestador.PerfilId, origen = "Ficha", canal = "Whatsapp" });
        Assert.Equal(HttpStatusCode.OK, contacto.StatusCode);
        var contactoId = await IdAsync(contacto);

        // API-47: todavía no. Dice por qué y desde cuándo.
        var antes = (await autor.Http.GetFromJsonAsync<JsonDocument>(
            $"/api/mi/elegibilidad?perfilId={prestador.PerfilId}"))!.RootElement;
        Assert.False(antes.GetProperty("elegible").GetBoolean());
        Assert.Equal("VentanaDeContacto", antes.GetProperty("motivo").GetString());
        Assert.True(antes.GetProperty("puedeDesde").GetDateTime() > DateTime.UtcNow.AddDays(6));

        // API-48 antes de tiempo: 403 con el motivo, y no se crea nada.
        var temprano = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId), "k-temprano");
        Assert.Equal(HttpStatusCode.Forbidden, temprano.StatusCode);
        Assert.Contains("7 días", await temprano.Content.ReadAsStringAsync());

        // Pasan los 7 días.
        await EnvejecerContactoAsync(contactoId, TimeSpan.FromDays(8));
        var despues = (await autor.Http.GetFromJsonAsync<JsonDocument>(
            $"/api/mi/elegibilidad?perfilId={prestador.PerfilId}"))!.RootElement;
        Assert.True(despues.GetProperty("elegible").GetBoolean());
        Assert.Equal(contactoId, despues.GetProperty("contactoId").GetGuid());

        // API-48: publica. 201, Location y la reseña con su plazo de edición.
        var clave = Guid.NewGuid().ToString();
        var creada = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId, 4), clave);
        Assert.Equal(HttpStatusCode.Created, creada.StatusCode);
        var cuerpo = (await creada.Content.ReadFromJsonAsync<JsonDocument>())!.RootElement;
        var resenaId = cuerpo.GetProperty("id").GetGuid();
        Assert.Equal($"/api/resenas/{resenaId}", creada.Headers.Location!.OriginalString);
        Assert.Equal(4, cuerpo.GetProperty("calificacion").GetInt32());
        Assert.Equal("Publicada", cuerpo.GetProperty("estado").GetString());
        Assert.True(cuerpo.GetProperty("editableHasta").GetDateTime() > DateTime.UtcNow.AddHours(71));

        // Doble envío: 200 con la MISMA reseña, sin duplicar.
        var repetida = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId, 4), clave);
        Assert.Equal(HttpStatusCode.OK, repetida.StatusCode);
        Assert.Equal(resenaId, (await repetida.Content.ReadFromJsonAsync<JsonDocument>())!.RootElement.GetProperty("id").GetGuid());

        using (var ctx = ContextoDePrueba.Crear())
        {
            Assert.Equal(1, await ctx.Resenas.CountAsync(x => x.ContactoId == contactoId));
            var perfil = await ctx.PerfilesPrestador.AsNoTracking().SingleAsync(p => p.Id == prestador.PerfilId);
            Assert.Equal(1, perfil.TotalResenas);
            Assert.Equal(4.0m, perfil.PromedioCalificacion);
            Assert.Equal(1, await ctx.Notificaciones.CountAsync(n => n.DestinatarioId == prestador.UsuarioId
                && n.Tipo == TipoNotificacion.ResenaNueva));
        }

        // API-50: el prestador responde (201) y vuelve a responder (200, edita).
        var respuesta = await prestador.EnviarAsync(HttpMethod.Post, $"/api/resenas/{resenaId}/respuesta",
            new { texto = "Muchas gracias por tu comentario." });
        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var edicion = await prestador.EnviarAsync(HttpMethod.Post, $"/api/resenas/{resenaId}/respuesta",
            new { texto = "Muchas gracias, quedamos atentos." });
        Assert.Equal(HttpStatusCode.OK, edicion.StatusCode);

        // Lectura pública SIN sesión: la reseña y la respuesta, y NADA de quién la escribió.
        var anonimo = Visitante();
        var publica = await anonimo.Http.GetAsync($"/api/prestadores/{prestador.Slug}/resenas");
        Assert.Equal(HttpStatusCode.OK, publica.StatusCode);
        var crudo = await publica.Content.ReadAsStringAsync();
        Assert.Contains("Excelente atención", crudo);
        Assert.Contains("Muchas gracias, quedamos atentos.", crudo);
        SinIdentidad(crudo, autor, contactoId);
    }

    /// <summary>Lo que no puede aparecer en NINGUNA respuesta pública, buscado en el texto crudo.</summary>
    private static void SinIdentidad(string crudo, Persona autor, Guid contactoId)
    {
        Assert.DoesNotContain(autor.UsuarioId.ToString(), crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(autor.Correo, crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(contactoId.ToString(), crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("autor", crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("correo", crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("estado", crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("editableHasta", crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("contacto", crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("usuario", crudo, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// API-65. Lo que de verdad separa mis reseñas de las de cualquier otro es el FILTRO POR
    /// AUTOR de la consulta, y eso solo se puede comprobar contra la base: la sesión decide
    /// quién soy y no hay ningún parámetro con el que pedir las de otra persona.
    /// </summary>
    [Fact]
    public async Task Mis_reseñas_son_solo_las_mias_y_traen_el_plazo_de_edicion()
    {
        var (autor, prestador, contactoId) = await ConContactoMaduroAsync();
        var miaId = await PublicadaAsync(autor, contactoId, cal: 4);

        // Otra persona, otro prestador, otra reseña: no puede aparecer en la lista del primero.
        var otroPrestador = await UnaPersonaAsync("prestador", publicado: true);
        var otroAutor = await UnaPersonaAsync("buscador");
        var otroContacto = await otroAutor.EnviarAsync(HttpMethod.Post, "/api/contactos",
            new { perfilId = otroPrestador.PerfilId, origen = "Ficha", canal = "Telefono" });
        var otroContactoId = await IdAsync(otroContacto);
        await EnvejecerContactoAsync(otroContactoId, TimeSpan.FromDays(8));
        var ajenaId = await PublicadaAsync(otroAutor, otroContactoId);

        var mias = (await autor.Http.GetFromJsonAsync<JsonDocument>("/api/mi/resenas"))!.RootElement;

        var ids = mias.EnumerateArray().Select(r => r.GetProperty("id").GetGuid()).ToList();
        Assert.Equal(new[] { miaId }, ids);
        Assert.DoesNotContain(ajenaId, ids);

        var mia = mias.EnumerateArray().Single();
        Assert.Equal(prestador.Slug, mia.GetProperty("perfilSlug").GetString());
        Assert.Equal("Publicada", mia.GetProperty("estado").GetString());
        // Sin cita de por medio: es el «contacto directo, sin cita» que se rotula en la pantalla.
        Assert.Equal("Directo", mia.GetProperty("origen").GetString());
        Assert.True(mia.GetProperty("editableHasta").GetDateTime() > DateTime.UtcNow.AddHours(71));
    }

    /// <summary>
    /// La otra rama del origen, la que el doble en memoria NO puede demostrar: que el
    /// `LEFT JOIN` al contacto de la consulta real distingue de verdad una cita de un contacto
    /// directo. Si la traducción a SQL se rompiera, todo saldría «Directo» y la etiqueta mentiría.
    /// </summary>
    [Fact]
    public async Task Mis_reseñas_dicen_Cita_cuando_el_contacto_nacio_de_una_cita()
    {
        var (autor, _, contactoId) = await ConContactoMaduroAsync();
        var citaId = await ConCitaRealizadaAsync(contactoId);
        await PublicadaAsync(autor, contactoId);

        var mias = (await autor.Http.GetFromJsonAsync<JsonDocument>("/api/mi/resenas"))!.RootElement;

        var mia = mias.EnumerateArray().Single();
        Assert.Equal("Cita", mia.GetProperty("origen").GetString());
        // Ni aquí, que es la lista PROPIA, viaja con qué cita ni con qué contacto: el origen y nada
        // más (minimización de datos, decisión del 11-nov-2026).
        var crudo = mias.GetRawText();
        Assert.DoesNotContain(citaId.ToString(), crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(contactoId.ToString(), crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("citaId", crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("contacto", crudo, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// El origen también viaja en lo PÚBLICO, que es donde se lee la etiqueta «contacto directo,
    /// sin cita», y ahí se mira en los BYTES: el rótulo sí, el identificador de la cita no.
    /// </summary>
    [Fact]
    public async Task La_lectura_publica_dice_el_origen_y_no_la_cita_que_lo_habilito()
    {
        var (autor, prestador, contactoId) = await ConContactoMaduroAsync();
        var citaId = await ConCitaRealizadaAsync(contactoId);
        await PublicadaAsync(autor, contactoId);

        var publica = await Visitante().Http.GetAsync($"/api/prestadores/{prestador.Slug}/resenas");
        Assert.Equal(HttpStatusCode.OK, publica.StatusCode);
        var crudo = await publica.Content.ReadAsStringAsync();

        Assert.Contains("\"origen\":\"Cita\"", crudo);
        Assert.DoesNotContain(citaId.ToString(), crudo, StringComparison.OrdinalIgnoreCase);
        SinIdentidad(crudo, autor, contactoId);
    }

    /// <summary>
    /// Spec 2026-12-23, 3.2, en la API de verdad: una cita terminada hace 2 días NO habilita la
    /// reseña de servicio. API-47 lo dice con el motivo de la ventana y la fecha, y API-48
    /// responde 403. Este caso es el que el doble en memoria no podía atrapar: el bloque
    /// horario tiene que llegar desde la base.
    /// </summary>
    [Fact]
    public async Task Una_cita_realizada_hace_2_dias_no_habilita_la_resena_hasta_vencer_la_ventana()
    {
        var (autor, prestador, contactoId) = await ConContactoMaduroAsync();
        await ConCitaRealizadaAsync(contactoId, diasDesdeElFin: 2);

        var eleg = (await autor.Http.GetFromJsonAsync<JsonDocument>(
            $"/api/mi/elegibilidad?perfilId={prestador.PerfilId}"))!.RootElement;
        Assert.False(eleg.GetProperty("elegible").GetBoolean());
        Assert.Equal("VentanaDeAcusacionAbierta", eleg.GetProperty("motivo").GetString());
        Assert.True(eleg.GetProperty("puedeDesde").GetDateTime() > DateTime.UtcNow.AddDays(4));

        var publicar = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId), "k-ventana");
        Assert.Equal(HttpStatusCode.Forbidden, publicar.StatusCode);
    }

    [Fact]
    public async Task Las_reseñas_de_una_ficha_que_no_existe_o_no_esta_publicada_responden_404()
    {
        var v = Visitante();
        var borrador = await UnaPersonaAsync("prestador");      // sin publicar

        var inexistente = await v.Http.GetAsync("/api/prestadores/no-existe-este-slug/resenas");
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);

        using var ctx = ContextoDePrueba.Crear();
        var slug = (await ctx.PerfilesPrestador.AsNoTracking().SingleAsync(p => p.UsuarioId == borrador.UsuarioId)).Slug;
        var sinPublicar = await v.Http.GetAsync($"/api/prestadores/{slug}/resenas");
        Assert.Equal(HttpStatusCode.NotFound, sinPublicar.StatusCode);
    }

    [Fact]
    public async Task Un_cursor_invalido_en_la_lectura_publica_responde_400()
    {
        var prestador = await UnaPersonaAsync("prestador", publicado: true);

        var r = await Visitante().Http.GetAsync($"/api/prestadores/{prestador.Slug}/resenas?cursor=%25%25no");

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    // ------------------------------------------------------------- validación y datos personales

    [Theory]
    [InlineData(0, Texto)]
    [InlineData(6, Texto)]
    [InlineData(5, "muy corto")]
    public async Task Calificacion_o_comentario_invalidos_responden_400_sin_crear_nada(int cal, string texto)
    {
        var (autor, _, contactoId) = await ConContactoMaduroAsync();

        var r = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId, cal, texto), "k");

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
        using var ctx = ContextoDePrueba.Crear();
        Assert.False(await ctx.Resenas.AnyAsync(x => x.ContactoId == contactoId));
    }

    [Fact]
    public async Task Un_comentario_enorme_se_rechaza_en_el_borde_sin_llegar_a_la_base()
    {
        var (autor, _, contactoId) = await ConContactoMaduroAsync();

        var r = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas",
            CuerpoResena(contactoId, 5, new string('a', 100_000)), "k");

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Datos_personales_en_el_texto_avisan_con_422_y_enviar_igual_publica()
    {
        var (autor, _, contactoId) = await ConContactoMaduroAsync();
        var texto = "Muy bien todo, pueden llamarlo al +56 9 8765 4321 si necesitan referencias.";

        var aviso = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId, 5, texto), "k1");
        Assert.Equal(HttpStatusCode.UnprocessableEntity, aviso.StatusCode);
        // api-rest.md: TODOS los errores viajan como problem+json, tambien este, que es el unico
        // que ademas lleva datos que hay que mostrar.
        Assert.Equal("application/problem+json", aviso.Content.Headers.ContentType!.MediaType);
        var cuerpo = (await aviso.Content.ReadFromJsonAsync<JsonDocument>())!.RootElement;
        Assert.Equal("Revisa tu comentario", cuerpo.GetProperty("title").GetString());
        Assert.Contains("datos personales", cuerpo.GetProperty("detail").GetString()!);
        Assert.True(cuerpo.GetProperty("requiereConfirmacion").GetBoolean());
        Assert.NotEmpty(cuerpo.GetProperty("fragmentos").EnumerateArray());
        using (var ctx = ContextoDePrueba.Crear())
            Assert.False(await ctx.Resenas.AnyAsync(x => x.ContactoId == contactoId));

        var igual = await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId, 5, texto, true), "k1");
        Assert.Equal(HttpStatusCode.Created, igual.StatusCode);
    }

    [Fact]
    public async Task El_html_del_comentario_viaja_crudo_y_nunca_como_marcado()
    {
        var (autor, prestador, contactoId) = await ConContactoMaduroAsync();
        var crudo = "<img src=x onerror=alert(1)> Muy buen servicio, todo claro y a tiempo";

        Assert.Equal(HttpStatusCode.Created,
            (await autor.EnviarAsync(HttpMethod.Post, "/api/resenas", CuerpoResena(contactoId, 5, crudo), "k")).StatusCode);

        var r = await Visitante().Http.GetAsync($"/api/prestadores/{prestador.Slug}/resenas");
        Assert.StartsWith("application/json", r.Content.Headers.ContentType!.MediaType);   // JSON, no HTML
        var texto = (await r.Content.ReadFromJsonAsync<JsonDocument>())!.RootElement
            .GetProperty("resenas")[0].GetProperty("comentario").GetString();
        Assert.Equal(crudo, texto);      // sin alterar: escapar es cosa de quien lo pinta (RN-S5-04)
        Assert.Equal("nosniff", r.Headers.GetValues("X-Content-Type-Options").Single());
    }

    // ------------------------------------------------------------- editar

    [Fact]
    public async Task Editar_funciona_para_el_autor_y_responde_404_a_cualquier_otra_persona()
    {
        var (autor, prestador, contactoId) = await ConContactoMaduroAsync();
        var id = await PublicadaAsync(autor, contactoId, 5);
        var otra = await UnaPersonaAsync("buscador");

        var ajena = await otra.EnviarAsync(HttpMethod.Put, $"/api/resenas/{id}",
            new { calificacion = 1, comentario = "Intento editar una reseña que no escribí yo." });
        Assert.Equal(HttpStatusCode.NotFound, ajena.StatusCode);

        var propia = await autor.EnviarAsync(HttpMethod.Put, $"/api/resenas/{id}",
            new { calificacion = 3, comentario = "Lo pensé mejor y fue un servicio normal, sin más." });
        Assert.Equal(HttpStatusCode.OK, propia.StatusCode);
        var cuerpo = (await propia.Content.ReadFromJsonAsync<JsonDocument>())!.RootElement;
        Assert.True(cuerpo.GetProperty("editada").GetBoolean());
        Assert.Equal(3, cuerpo.GetProperty("calificacion").GetInt32());

        using var ctx = ContextoDePrueba.Crear();
        Assert.Equal(3.0m, (await ctx.PerfilesPrestador.AsNoTracking().SingleAsync(p => p.Id == prestador.PerfilId)).PromedioCalificacion);
    }

    [Fact]
    public async Task Editar_pasadas_las_72_horas_responde_422()
    {
        var (autor, _, contactoId) = await ConContactoMaduroAsync();
        var id = await PublicadaAsync(autor, contactoId, 5);
        using (var ctx = ContextoDePrueba.Crear())
            await ctx.Resenas.Where(r => r.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.EditableHasta, DateTime.UtcNow.AddMinutes(-1)));

        var r = await autor.EnviarAsync(HttpMethod.Put, $"/api/resenas/{id}",
            new { calificacion = 1, comentario = "Ya pasó el plazo pero quiero cambiarla igual." });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, r.StatusCode);
    }

    // ------------------------------------------------------------- responder

    [Fact]
    public async Task Solo_el_dueño_del_perfil_responde_y_los_demas_reciben_404()
    {
        var (autor, _, contactoId) = await ConContactoMaduroAsync();
        var id = await PublicadaAsync(autor, contactoId);
        var otroPrestador = await UnaPersonaAsync("prestador", publicado: true);

        var r1 = await otroPrestador.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/respuesta", new { texto = "No es mi reseña." });
        var r2 = await autor.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/respuesta", new { texto = "Me respondo a mí mismo." });
        var r3 = await otroPrestador.EnviarAsync(HttpMethod.Post, $"/api/resenas/{Guid.NewGuid()}/respuesta", new { texto = "Inexistente." });

        Assert.Equal(HttpStatusCode.NotFound, r1.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, r2.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, r3.StatusCode);
        // Y el 404 de "no es tuya" es indistinguible del de "no existe".
        Assert.Equal(await CuerpoComparable.De(r1), await CuerpoComparable.De(r3));
    }

    // ------------------------------------------------------------- reportar y moderar

    [Fact]
    public async Task Dos_reportes_graves_de_personas_distintas_ocultan_la_reseña_de_la_lectura_publica_y_del_recuento_al_instante()
    {
        var (autor, prestador, contactoId) = await ConContactoMaduroAsync();
        var id = await PublicadaAsync(autor, contactoId);
        var primera = await UnaPersonaAsync("buscador");
        var segunda = await UnaPersonaAsync("buscador");

        // Auditoría 22-nov: el prestador reseñado no reporta las reseñas de su propio perfil.
        var delDueno = await prestador.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte",
            new { motivo = "LenguajeDeOdio", detalle = "No me gustó lo que dice." });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, delDueno.StatusCode);

        // Un solo reporte grave: va a la cola, pero la reseña sigue a la vista.
        var rep1 = await primera.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte",
            new { motivo = "LenguajeDeOdio", detalle = "Insultos en el texto." });
        Assert.Equal(HttpStatusCode.NoContent, rep1.StatusCode);
        var conUno = (await Visitante().Http.GetFromJsonAsync<JsonDocument>($"/api/prestadores/{prestador.Slug}/resenas"))!.RootElement;
        Assert.Single(conUno.GetProperty("resenas").EnumerateArray());

        var rep = await segunda.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte",
            new { motivo = "DatosPersonales", detalle = "Trae un teléfono." });
        Assert.Equal(HttpStatusCode.NoContent, rep.StatusCode);

        var publica = (await Visitante().Http.GetFromJsonAsync<JsonDocument>($"/api/prestadores/{prestador.Slug}/resenas"))!.RootElement;
        Assert.Empty(publica.GetProperty("resenas").EnumerateArray());
        using var ctx = ContextoDePrueba.Crear();
        Assert.Equal(0, (await ctx.PerfilesPrestador.AsNoTracking().SingleAsync(p => p.Id == prestador.PerfilId)).TotalResenas);

        // El mismo reclamo dos veces es un 409, y el autor no puede reportar la suya.
        var otra = await primera.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte", new { motivo = "Falsedad" });
        Assert.Equal(HttpStatusCode.Conflict, otra.StatusCode);
        var propia = await autor.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte", new { motivo = "Falsedad" });
        Assert.Equal(HttpStatusCode.UnprocessableEntity, propia.StatusCode);
    }

    [Fact]
    public async Task Un_motivo_de_reporte_que_no_existe_responde_400()
    {
        var (autor, prestador, contactoId) = await ConContactoMaduroAsync();
        var id = await PublicadaAsync(autor, contactoId);

        var r = await prestador.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte", new { motivo = "Aburrida" });

        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task La_cola_y_resolver_son_solo_del_moderador()
    {
        var comun = await UnaPersonaAsync("buscador");
        var reporteInventado = Guid.NewGuid();

        var cola = await comun.Http.GetAsync("/api/interno/reportes/cola");
        var resolver = await comun.EnviarAsync(HttpMethod.Post, $"/api/interno/reportes/{reporteInventado}/resolver",
            new { decision = "retirar", motivo = "Quiero borrar una reseña ajena." });

        Assert.Equal(HttpStatusCode.Forbidden, cola.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, resolver.StatusCode);
    }

    [Fact]
    public async Task El_moderador_ve_la_cola_sin_identidades_resuelve_y_la_reseña_se_retira()
    {
        var (autor, prestador, contactoId) = await ConContactoMaduroAsync();
        var id = await PublicadaAsync(autor, contactoId, 1);
        var reportante = await UnaPersonaAsync("buscador");
        await reportante.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte", new { motivo = "Falsedad", detalle = "No fue cliente." });
        var mod = await UnaPersonaAsync("buscador", tambienModerador: true);

        var colaRespuesta = await mod.Http.GetAsync("/api/interno/reportes/cola");
        Assert.Equal(HttpStatusCode.OK, colaRespuesta.StatusCode);
        var crudo = await colaRespuesta.Content.ReadAsStringAsync();
        var fila = JsonDocument.Parse(crudo).RootElement.EnumerateArray()
            .Single(f => f.GetProperty("resenaId").GetGuid() == id);
        Assert.Equal("Falsedad", fila.GetProperty("motivo").GetString());
        Assert.Contains("Excelente atención", crudo);
        // El moderador ve el reclamo y la reseña, no quién es cada parte.
        Assert.DoesNotContain(autor.UsuarioId.ToString(), crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(autor.Correo, crudo, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(prestador.Correo, crudo, StringComparison.OrdinalIgnoreCase);

        var reporteId = fila.GetProperty("reporteId").GetGuid();
        var sinMotivo = await mod.EnviarAsync(HttpMethod.Post, $"/api/interno/reportes/{reporteId}/resolver",
            new { decision = "retirar", motivo = "no" });
        var decisionRara = await mod.EnviarAsync(HttpMethod.Post, $"/api/interno/reportes/{reporteId}/resolver",
            new { decision = "borrar", motivo = "Un motivo suficientemente largo." });
        Assert.Equal(HttpStatusCode.BadRequest, sinMotivo.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, decisionRara.StatusCode);

        var ok = await mod.EnviarAsync(HttpMethod.Post, $"/api/interno/reportes/{reporteId}/resolver",
            new { decision = "retirar", motivo = "Reseña falsa: la persona nunca contrató el servicio." });
        Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);

        var otraVez = await mod.EnviarAsync(HttpMethod.Post, $"/api/interno/reportes/{reporteId}/resolver",
            new { decision = "mantener", motivo = "Segunda decisión sobre el mismo reclamo." });
        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);

        using var ctx = ContextoDePrueba.Crear();
        Assert.Equal(EstadoResena.Retirada, (await ctx.Resenas.AsNoTracking().SingleAsync(r => r.Id == id)).Estado);
        Assert.Equal(0, (await ctx.PerfilesPrestador.AsNoTracking().SingleAsync(p => p.Id == prestador.PerfilId)).TotalResenas);
        Assert.Contains(await ctx.Auditoria.AsNoTracking().Where(a => a.EntidadId == id).ToListAsync(),
            a => a.Accion == "resena.retirada" && a.ActorId == mod.UsuarioId);
    }

    [Fact]
    public async Task El_moderador_no_resuelve_un_reclamo_sobre_su_propia_reseña_y_no_lo_ve_en_la_cola()
    {
        var prestador = await UnaPersonaAsync("prestador", publicado: true);
        var mod = await UnaPersonaAsync("buscador", tambienModerador: true);
        var c = await mod.EnviarAsync(HttpMethod.Post, "/api/contactos",
            new { perfilId = prestador.PerfilId, origen = "Ficha", canal = "Correo" });
        var contactoId = await IdAsync(c);
        await EnvejecerContactoAsync(contactoId, TimeSpan.FromDays(8));
        var id = await PublicadaAsync(mod, contactoId);
        var reportante = await UnaPersonaAsync("buscador");
        await reportante.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte", new { motivo = "Falsedad" });
        Guid reporteId;
        using (var ctx = ContextoDePrueba.Crear())
            reporteId = (await ctx.ReportesResena.AsNoTracking().SingleAsync(r => r.ResenaId == id)).Id;

        var cola = (await mod.Http.GetFromJsonAsync<JsonDocument>("/api/interno/reportes/cola"))!.RootElement;
        var resolver = await mod.EnviarAsync(HttpMethod.Post, $"/api/interno/reportes/{reporteId}/resolver",
            new { decision = "retirar", motivo = "Intento retirar mi propia reseña." });

        Assert.DoesNotContain(cola.EnumerateArray(), f => f.GetProperty("reporteId").GetGuid() == reporteId);
        Assert.Equal(HttpStatusCode.NotFound, resolver.StatusCode);
    }

    [Fact]
    public async Task Tras_mantener_quien_reporto_recibe_409_y_la_reseña_sigue_a_la_vista()
    {
        var (autor, prestador, contactoId) = await ConContactoMaduroAsync();
        var id = await PublicadaAsync(autor, contactoId);
        var reportante = await UnaPersonaAsync("buscador");
        var mod = await UnaPersonaAsync("buscador", tambienModerador: true);
        await reportante.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte", new { motivo = "LenguajeDeOdio" });
        Guid reporteId;
        using (var ctx = ContextoDePrueba.Crear())
            reporteId = (await ctx.ReportesResena.AsNoTracking().SingleAsync(r => r.ResenaId == id)).Id;
        var mantener = await mod.EnviarAsync(HttpMethod.Post, $"/api/interno/reportes/{reporteId}/resolver",
            new { decision = "mantener", motivo = "Revisada: no hay lenguaje de odio en el texto." });
        Assert.Equal(HttpStatusCode.NoContent, mantener.StatusCode);

        var otraVez = await reportante.EnviarAsync(HttpMethod.Post, $"/api/resenas/{id}/reporte", new { motivo = "DatosPersonales" });

        Assert.Equal(HttpStatusCode.Conflict, otraVez.StatusCode);
        var publica = (await Visitante().Http.GetFromJsonAsync<JsonDocument>($"/api/prestadores/{prestador.Slug}/resenas"))!.RootElement;
        Assert.Single(publica.GetProperty("resenas").EnumerateArray());
    }

    // ------------------------------------------------------------- contacto

    [Fact]
    public async Task Registrar_un_contacto_valida_el_cuerpo_y_no_permite_el_origen_cita_desde_fuera()
    {
        var prestador = await UnaPersonaAsync("prestador", publicado: true);
        var autor = await UnaPersonaAsync("buscador");

        var origenRaro = await autor.EnviarAsync(HttpMethod.Post, "/api/contactos",
            new { perfilId = prestador.PerfilId, origen = "Paloma", canal = "Telefono" });
        var porCita = await autor.EnviarAsync(HttpMethod.Post, "/api/contactos",
            new { perfilId = prestador.PerfilId, origen = "Cita", canal = "Telefono" });
        var inexistente = await autor.EnviarAsync(HttpMethod.Post, "/api/contactos",
            new { perfilId = Guid.NewGuid(), origen = "Ficha", canal = "Telefono" });

        Assert.Equal(HttpStatusCode.BadRequest, origenRaro.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, porCita.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
    }

    [Fact]
    public async Task La_elegibilidad_sin_contacto_dice_que_falta_y_sin_perfil_responde_400()
    {
        var prestador = await UnaPersonaAsync("prestador", publicado: true);
        var autor = await UnaPersonaAsync("buscador");

        var sin = (await autor.Http.GetFromJsonAsync<JsonDocument>(
            $"/api/mi/elegibilidad?perfilId={prestador.PerfilId}"))!.RootElement;
        var sinParametro = await autor.Http.GetAsync("/api/mi/elegibilidad");

        Assert.False(sin.GetProperty("elegible").GetBoolean());
        Assert.Equal("SinContacto", sin.GetProperty("motivo").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, sinParametro.StatusCode);
    }

    /// <summary>
    /// API-47 no puede ser un oráculo de perfiles que no se ven (auditoría del 21-nov-2026).
    /// Antes, un perfil en borrador respondía 200 con <c>SinContacto</c> y uno inexistente 404:
    /// bastaba mirar el código para saber qué identificador era un perfil sin publicar. Ahora los
    /// dos responden lo MISMO, igual que la lectura pública de reseñas.
    /// </summary>
    [Theory]
    [InlineData(EstadoPerfil.Borrador)]
    [InlineData(EstadoPerfil.Despublicado)]
    public async Task Elegibilidad_de_un_perfil_no_publicado_responde_igual_que_uno_inexistente(EstadoPerfil estado)
    {
        var prestador = await UnaPersonaAsync("prestador");
        var autor = await UnaPersonaAsync("buscador");
        Guid perfilId;
        using (var ctx = ContextoDePrueba.Crear())
        {
            var perfil = await ctx.PerfilesPrestador.SingleAsync(x => x.UsuarioId == prestador.UsuarioId);
            perfil.Estado = estado;
            perfil.RubroId = 1;
            await ctx.SaveChangesAsync();
            perfilId = perfil.Id;
        }

        var oculto = await autor.Http.GetAsync($"/api/mi/elegibilidad?perfilId={perfilId}");
        var inexistente = await autor.Http.GetAsync($"/api/mi/elegibilidad?perfilId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, inexistente.StatusCode);
        Assert.Equal(inexistente.StatusCode, oculto.StatusCode);
        Assert.Equal(await CuerpoComparable.De(inexistente), await CuerpoComparable.De(oculto));
    }
}
