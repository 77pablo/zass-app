using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.RateLimiting;
using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;

namespace Zass.Api.Configuracion;

/// <summary>
/// Los cuatro grupos de limite de tasa de seguridad.md, seccion 1.
///
/// Los nombres son los del documento para que el endpoint se lea igual que la tabla:
/// si api-rest.md dice que API-09 es del grupo A, el codigo dice Tasa.Autenticacion.
/// </summary>
public static class Tasa
{
    public const string Publico = "P";
    public const string Autenticacion = "A";
    public const string General = "G";
    public const string Sensible = "S";

    /// <summary>
    /// Sondas de disponibilidad (/api/salud/lista). Grupo aparte del documento: la plataforma
    /// de alojamiento la consulta sola cada pocos segundos y no puede gastar el cupo publico.
    /// </summary>
    public const string Salud = "Salud";

    /// <summary>
    /// Las fotos publicas (API-73). Aparte del publico porque una sola pagina de resultados trae
    /// hasta 24: en el mismo cupo, mirar fotos dejaba a la persona sin poder buscar.
    /// </summary>
    public const string Fotos = "Fotos";

    public static readonly string[] Todos = { Publico, Autenticacion, General, Sensible, Salud, Fotos };
}

/// <summary>Politicas de autorizacion por rol interno (TBL-02).</summary>
public static class Politicas
{
    public const string Verificador = "verificador";
    public const string RolVerificador = "verificador";
    public const string Administrador = "administrador";
    public const string RolAdministrador = "administrador";
    public const string Moderador = "moderador";
    public const string RolModerador = "moderador";
}

public static class ConfiguracionDeSeguridad
{
    public const string CookieAcceso = "zass_sesion";

    /// <summary>
    /// El claim de la cookie de acceso con el sello de seguridad de la cuenta. Se compara con el de
    /// la base en cada peticion (<see cref="SelloDeSeguridad"/>).
    /// </summary>
    public const string ClaimSello = "sello";
    public const string CookieRefresco = "zass_refresco";
    public const string CabeceraCsrf = "X-CSRF-Token";

    /// <summary>
    /// HSTS: dos anos (63 072 000 s) y subdominios.
    ///
    /// <para>
    /// Antes la API mandaba <c>max-age=2592000</c> (30 dias): el valor por omision de UseHsts,
    /// que pisaba al que escribe UsarCabecerasDeSeguridad. Medido en produccion el 21-nov-2026.
    /// </para>
    /// <para>
    /// SIN <c>preload</c>, a proposito: entrar a la lista de precarga de los navegadores es un
    /// compromiso que tarda meses en deshacerse y obliga a HTTPS en TODO subdominio de zass.cl,
    /// presente y futuro. Esa decision es de Pablo, no de un cambio de codigo.
    /// </para>
    /// </summary>
    public static readonly TimeSpan DuracionHsts = TimeSpan.FromDays(730);
    public const string ValorHsts = "max-age=63072000; includeSubDomains";

    /// <summary>La configuracion de UseHsts, con <see cref="DuracionHsts"/> y sin preload.</summary>
    public static IServiceCollection AgregarHsts(this IServiceCollection servicios) =>
        servicios.AddHsts(o =>
        {
            o.MaxAge = DuracionHsts;
            o.IncludeSubDomains = true;
            o.Preload = false;
        });

    /// <summary>DT-08. El token de acceso dura 15 min; el de refresco, 30 dias.</summary>
    public static readonly TimeSpan VidaDelAcceso = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Los limites vienen de configuracion, con los valores del documento por omision.
    /// No es para poder relajarlos en produccion: es para que una prueba pueda fijar el
    /// limite que quiere comprobar sin que las demas pruebas se queden sin cupo, porque
    /// todas salen de la misma IP.
    /// </summary>
    public static IServiceCollection AgregarLimiteDeTasa(
        this IServiceCollection servicios, IConfiguration? configuracion = null)
    {
        var seccion = configuracion?.GetSection("Zass:Tasa");
        int Limite(string grupo, int porOmision) =>
            int.TryParse(seccion?[grupo], out var valor) && valor > 0 ? valor : porOmision;

        servicios.AddRateLimiter(opciones =>
        {
            opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // Nunca se revela cuantos intentos quedan: seria informacion util para
            // quien ataca. Solo cuanto esperar.
            opciones.OnRejected = async (contexto, ct) => await ResponderDemasiadasAsync(contexto.HttpContext, ct);

            // Dos numeros por grupo: por CUENTA cuando hay sesion y por IP cuando no. El de la IP
            // es holgado a proposito: las redes moviles ponen a cientos de personas detras de una
            // misma direccion, y con el cupo de una sola persona se bloqueaban entre ellas.
            Ventana(opciones, Tasa.Publico, Limite(Tasa.Publico, 3000), Limite("CuentaP", 600));
            // La cuenta conserva el 5 de siempre. Los intentos contra UN correo tienen ademas su
            // propio tope de 5 por IP: ver LimitePorCorreo.
            Ventana(opciones, Tasa.Autenticacion, Limite(Tasa.Autenticacion, 100), Limite("CuentaA", 5));
            Ventana(opciones, Tasa.General, Limite(Tasa.General, 1000), Limite("CuentaG", 300));
            // Sin sesion este grupo solo puede responder 401; el cupo por IP no puede ser 10 o
            // quien tiene la sesion vencida recibiria 429 en vez del 401 que hace renovarla.
            Ventana(opciones, Tasa.Sensible, Limite(Tasa.Sensible, 100), Limite("CuentaS", 10));
            Ventana(opciones, Tasa.Fotos, Limite(Tasa.Fotos, 10_000), Limite("CuentaFotos", 3000));

            // Mas holgado a proposito: ver EndpointsSalud. Sigue siendo un tope, para que la
            // ruta no sirva de martillo contra la base.
            Ventana(opciones, Tasa.Salud, Limite(Tasa.Salud, 2000), Limite(Tasa.Salud, 2000));
        });

        // Con fábrica: el valor se lee al usarlo, igual que los de arriba, y no al registrar.
        servicios.AddSingleton(_ => new LimitePorCorreo(Limite("Correo", 5), VentanaDeTasa));
        return servicios;
    }

    /// <summary>
    /// Particionado por cuenta si hay sesion y por IP si no, 15 minutos de ventana. Por eso el
    /// limitador corre DESPUES de la autenticacion (Program.cs): una cookie falsa no se descifra y
    /// cuenta como IP. Los contadores estan en memoria
    /// (no hay Redis — no existe ningun paquete de Redis en el proyecto) y un contador
    /// por proceso multiplicaria el limite por el numero de replicas.
    ///
    /// La IP es RemoteIpAddress, que UseForwardedHeaders reescribe SOLO si la conexion directa
    /// viene de un proxy de confianza (ProxiesDeConfianza). Aqui no se lee X-Forwarded-For a
    /// mano a proposito: seria volver a creerle a cualquiera.
    /// </summary>
    private static void Ventana(RateLimiterOptions opciones, string nombre, int porIp, int porCuenta) =>
        opciones.AddPolicy(nombre, contexto =>
        {
            var cuenta = contexto.User.UsuarioId();
            return RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: cuenta is { } id
                    ? $"cuenta:{id:N}"
                    : $"ip:{contexto.Connection.RemoteIpAddress?.ToString() ?? "desconocida"}",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = cuenta is null ? porIp : porCuenta,
                    Window = VentanaDeTasa,
                    QueueLimit = 0,
                });
        });

    /// <summary>La ventana de todos los limites de tasa.</summary>
    private static readonly TimeSpan VentanaDeTasa = TimeSpan.FromMinutes(15);

    /// <summary>El 429 de la casa: el mismo lo mande el limitador o <see cref="LimitePorCorreo"/>.</summary>
    internal static async Task ResponderDemasiadasAsync(HttpContext http, CancellationToken ct)
    {
        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        http.Response.Headers.RetryAfter = "900";
        // Los nombres son los de RFC 7807 (`title`, `detail`, `status`), no `titulo`/`detalle`:
        // es el contrato que lee el cliente (`api/cliente.ts`) y el que usa el resto de la API
        // via Results.Problem. Con los nombres en castellano la respuesta era problem+json de
        // mentira: el cliente no encontraba nada que mostrar y el aviso del limitador no
        // llegaba nunca a la pantalla. `reintentarEn` se queda como extension, en castellano
        // porque es nuestra.
        await http.Response.WriteAsJsonAsync(new
        {
            title = "Demasiadas peticiones",
            detail = "Espera unos minutos antes de volver a intentar.",
            status = StatusCodes.Status429TooManyRequests,
            reintentarEn = 900,
            // Este cuerpo se escribe a mano, sin pasar por ProblemDetails, asi que
            // IdDePeticion.Configurar no lo alcanza: el identificador va aqui.
            idPeticion = http.TraceIdentifier,
        },
        // El tipo de contenido va AQUI y no en Response.ContentType antes de escribir:
        // WriteAsJsonAsync pone el suyo ("application/json") al escribir y pisaba el
        // problem+json que se habia declarado una linea mas arriba. Se veia en la
        // respuesta de verdad, no en el codigo.
        options: null, contentType: "application/problem+json", cancellationToken: ct);
    }

    public static IServiceCollection AgregarAutenticacion(
        this IServiceCollection servicios, bool exigirHttps)
    {
        servicios
            .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(opciones =>
            {
                opciones.Cookie.Name = CookieAcceso;
                opciones.Cookie.HttpOnly = true;
                opciones.Cookie.SameSite = SameSiteMode.Lax;
                opciones.Cookie.SecurePolicy = exigirHttps
                    ? CookieSecurePolicy.Always
                    : CookieSecurePolicy.SameAsRequest;
                opciones.ExpireTimeSpan = VidaDelAcceso;
                opciones.SlidingExpiration = false;

                // Sello de seguridad (decision de Pablo, 22-nov-2026): cerrar todas las sesiones,
                // cambiar la contrasena, tocar el MFA o eliminar la cuenta invalidan al instante la
                // cookie de acceso, que sin esto valia hasta 15 minutos.
                opciones.Events.OnValidatePrincipal = SelloDeSeguridad.ValidarAsync;

                // Una API no redirige a una pagina de inicio de sesion: responde 401 y
                // 403 con cuerpo, y deja que el cliente decida.
                opciones.Events.OnRedirectToLogin = contexto =>
                {
                    contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                opciones.Events.OnRedirectToAccessDenied = async contexto =>
                {
                    contexto.Response.StatusCode = StatusCodes.Status403Forbidden;

                    // Rol del panel sin MFA (ManejadorRolVigente): el 403 lleva su codigo para que
                    // la pantalla mande a activarlo. Cualquier otro 403 sigue sin cuerpo.
                    if (contexto.HttpContext.Items.ContainsKey(MfaRequerido.Marca))
                        await contexto.Response.WriteAsJsonAsync(new
                        {
                            title = "Falta la verificación en dos pasos",
                            detail = MfaRequerido.Detalle,
                            status = StatusCodes.Status403Forbidden,
                            codigo = MfaRequerido.Codigo,
                            idPeticion = contexto.HttpContext.TraceIdentifier,
                        }, options: null, contentType: "application/problem+json");
                };
            });

        // El rol viaja en la cookie (ClaimTypes.Role, ver EndpointsIdentidad). Las politicas
        // internas son lo unico que protege /api/interno: un buscador o un prestador autenticado
        // recibe 403 antes de que el endpoint ejecute nada, ni siquiera para listar la cola.
        //
        // Ademas del claim, cada una revalida el rol EN LA BASE (RolVigenteEnBase): la cookie
        // dura 15 minutos y quitarle el rol a alguien, o suspenderlo, tiene que cortarle el panel
        // en la peticion siguiente, no un cuarto de hora despues.
        servicios.AddAuthorization(opciones =>
        {
            opciones.AddPolicy(Politicas.Verificador, p => p
                .RequireRole(Politicas.RolVerificador)
                .AddRequirements(new RolVigenteEnBase(Politicas.RolVerificador)));
            opciones.AddPolicy(Politicas.Administrador, p => p
                .RequireRole(Politicas.RolAdministrador)
                .AddRequirements(new RolVigenteEnBase(Politicas.RolAdministrador)));
            opciones.AddPolicy(Politicas.Moderador, p => p
                .RequireRole(Politicas.RolModerador)
                .AddRequirements(new RolVigenteEnBase(Politicas.RolModerador)));
        });
        // Scoped: consulta la base con el contexto de la peticion.
        servicios.AddScoped<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, ManejadorRolVigente>();
        servicios.AddAntiforgery(opciones =>
        {
            opciones.HeaderName = CabeceraCsrf;
            opciones.Cookie.Name = "zass_csrf";
            opciones.Cookie.HttpOnly = false;   // el cliente tiene que poder leerla
            opciones.Cookie.SameSite = SameSiteMode.Lax;

            // Por omision es SameAsRequest, y detras de un proxy que termina TLS la API ve
            // http: la cookie saldria sin Secure si el proxy no es de confianza. Igual que la
            // de sesion: Secure siempre salvo que se haya apagado ExigirHttps.
            opciones.Cookie.SecurePolicy = exigirHttps
                ? CookieSecurePolicy.Always
                : CookieSecurePolicy.SameAsRequest;
        });

        return servicios;
    }

    /// <summary>
    /// Las siete cabeceras de seguridad.md, seccion 4. Las pone la propia API, en su respuesta.
    ///
    /// El diseno original hablaba de que «N-01 Front Door» las repetiria por delante. Front Door es
    /// de Azure y Azure no se uso: el despliegue real es Cloudflare Pages (sitio) + Render (API) +
    /// Neon (base). Cloudflare Pages pone su propio juego de cabeceras al HTML del sitio
    /// (`frontend/public/_headers`), y esas NO cubren las respuestas de la API, que salen de Render.
    /// Por eso estas no son una repeticion de nada: son las unicas que trae la respuesta de la API.
    /// </summary>
    public static IApplicationBuilder UsarCabecerasDeSeguridad(this IApplicationBuilder app) =>
        app.Use(async (contexto, siguiente) =>
        {
            var cabeceras = contexto.Response.Headers;

            // Sin unsafe-inline ni unsafe-eval: descarta de raiz la clase de XSS mas
            // comun, al costo de que ningun estilo ni guion pueda vivir en el HTML.
            cabeceras["Content-Security-Policy"] =
                "default-src 'self'; "
                // img-src: solo el propio origen y `data:`. La API responde JSON y, en desarrollo,
                // Swagger UI, cuyas imagenes salen de /swagger (mismo origen) o van incrustadas como
                // `data:`. Aqui estuvo `https://*.blob.core.windows.net` (almacenamiento de Azure):
                // resto del plan que nunca se desplego. No hay nada alojado ahi — la foto del
                // prestador (`UrlFoto`) no se puede subir todavia y ninguna pantalla la pinta — asi
                // que era un origen de mas desde el que el navegador habria aceptado imagenes.
                // Lo vigila Zass.Arquitectura.Pruebas/CabecerasDeSeguridadPruebas.
                + "img-src 'self' data:; "
                // El navegador llama a /api/* en el mismo origen (proxy de Cloudflare Pages / Vite),
                // asi que 'self' cubre y no se deja un dominio inexistente en la CSP.
                + "connect-src 'self'; "
                + "frame-ancestors 'none'; base-uri 'self'; form-action 'self'";
            // El mismo valor que pone UseHsts (AgregarHsts). Este es el que sale cuando UseHsts no
            // actua (peticion en HTTP, o al host localhost); por eso tienen que coincidir.
            cabeceras["Strict-Transport-Security"] = ConfiguracionDeSeguridad.ValorHsts;
            cabeceras["X-Content-Type-Options"] = "nosniff";
            cabeceras["X-Frame-Options"] = "DENY";
            cabeceras["Referrer-Policy"] = "strict-origin-when-cross-origin";
            cabeceras["Permissions-Policy"] = "geolocation=(self), camera=(), microphone=()";
            cabeceras["Cross-Origin-Opener-Policy"] = "same-origin";

            await siguiente();
        });

    /// <summary>
    /// <c>Cache-Control: private, no-store</c> por omision en toda respuesta de <c>/api</c> y de
    /// <c>/t</c> que no haya fijado el suyo.
    ///
    /// <para>
    /// Antes lo ponian a mano solo API-05, la vCard (API-07) y los documentos; el resto de los
    /// endpoints con datos de la sesion (la cuenta, el perfil propio, las citas, las tarjetas, la
    /// suscripcion...) salian sin nada, y un proxy intermedio o el cache del navegador en un
    /// equipo compartido podian guardarlos. Endpoint por endpoint siempre se olvida uno: por eso
    /// va aqui, una vez, para la clase entera.
    /// </para>
    ///
    /// <para>
    /// Se decide en <c>OnStarting</c>, justo antes de mandar las cabeceras, para respetar lo que
    /// el endpoint haya puesto: la foto publica (API-73) declara su cache inmutable y la
    /// conserva, y el escaneo de la tarjeta (API-54) su propio <c>no-store</c>. Lo publico que no
    /// declara cache (catalogo, busqueda, planes) hoy no lo declara: si algun dia conviene
    /// cachearlo, lo dice el endpoint y esto no lo pisa.
    /// </para>
    /// </summary>
    public static IApplicationBuilder UsarCacheControlPrivado(this IApplicationBuilder app) =>
        app.Use(async (contexto, siguiente) =>
        {
            var ruta = contexto.Request.Path;
            if (ruta.StartsWithSegments("/api") || ruta.StartsWithSegments("/t"))
            {
                contexto.Response.OnStarting(() =>
                {
                    var cabeceras = contexto.Response.Headers;
                    if (string.IsNullOrEmpty(cabeceras.CacheControl))
                        cabeceras.CacheControl = "private, no-store";
                    return Task.CompletedTask;
                });
            }

            await siguiente();
        });
}

/// <summary>
/// Revisa en CADA peticion autenticada que el sello de la cookie siga siendo el de la cuenta.
///
/// <para>
/// Pablo pidio corte inmediato, asi que no hay intervalo de gracia: esto suma UNA lectura por
/// clave primaria (solo sello y estado, sin roles) por peticion autenticada, igual que ya hace
/// el rol del panel (<see cref="ManejadorRolVigente"/>).
/// </para>
///
/// <para>
/// Rechaza (y borra la cookie) si la cookie no trae el id o el sello (una cookie anterior a este
/// cambio: obliga a entrar de nuevo, que es lo correcto), si la cuenta no existe, esta eliminada o
/// el sello no coincide. Si la BASE FALLA no rompe la peticion ni cierra la sesion de todos por un
/// corte momentaneo: registra el error y deja pasar. La revocacion del refresco sigue siendo la
/// barrera principal; esto es endurecimiento.
/// </para>
/// </summary>
public static class SelloDeSeguridad
{
    public static async Task ValidarAsync(CookieValidatePrincipalContext contexto)
    {
        var usuarioId = contexto.Principal?.UsuarioId();
        var selloCookie = contexto.Principal?.FindFirst(ConfiguracionDeSeguridad.ClaimSello)?.Value;
        if (usuarioId is null || string.IsNullOrEmpty(selloCookie))
        {
            await RechazarAsync(contexto);
            return;
        }

        SelloDeCuenta? actual;
        try
        {
            var usuarios = contexto.HttpContext.RequestServices.GetRequiredService<IRepositorioUsuarios>();
            actual = await usuarios.SelloDeAsync(usuarioId.Value, contexto.HttpContext.RequestAborted);
        }
        catch (OperationCanceledException) when (contexto.HttpContext.RequestAborted.IsCancellationRequested)
        {
            throw;   // el cliente colgo: nadie espera respuesta
        }
        catch (Exception error)
        {
            contexto.HttpContext.RequestServices.GetService<ILoggerFactory>()
                ?.CreateLogger("Zass.SelloDeSeguridad")
                .LogError(error, "No se pudo leer el sello de seguridad; la peticion sigue (endurecimiento, no barrera).");
            return;
        }

        if (actual is null
            || actual.Estado == EstadoCuenta.Eliminada
            || !string.Equals(actual.Sello, selloCookie, StringComparison.Ordinal))
            await RechazarAsync(contexto);
    }

    private static async Task RechazarAsync(CookieValidatePrincipalContext contexto)
    {
        contexto.RejectPrincipal();
        await contexto.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
