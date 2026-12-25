using System.Text.Json.Serialization;
using FluentValidation;
using Zass.Api;
using Zass.Api.Configuracion;
using Zass.Api.Endpoints;
using Zass.Infraestructura.Configuracion;

var constructor = WebApplication.CreateBuilder(args);

// Las cookies de sesion llevan la marca Secure SIEMPRE, tambien en desarrollo: el
// entorno local tambien va por HTTPS (https://localhost:7277), con el certificado de
// `dotnet dev-certs`. Antes se apagaba en desarrollo y eso dejaba un hueco feo: la
// unica forma de probar que la cookie no viaja en claro era desplegar.
//
// Se puede apagar con Zass:ExigirHttps=false, y solo para eso: levantar en HTTP
// pelado cuando no haya certificado. Con la marca puesta y sin HTTPS, el navegador
// descarta la cookie y el fallo se ve como "no me deja entrar".
var exigirHttps = constructor.Configuration.GetValue("Zass:ExigirHttps", true);

constructor.Services
    .AgregarZass(constructor.Configuration)           // puertos, repositorios, MOD-01
    .AgregarLimiteDeTasa(constructor.Configuration)                            // los 4 grupos P, A, G, S (+ Salud y Fotos)
    .AgregarProxiesDeConfianza()                      // X-Forwarded-*: solo desde redes listadas
    .AgregarAutenticacion(exigirHttps)                // cookie de 15 min + CSRF
    .AgregarHsts()                                    // 2 anos + subdominios, sin preload
    .AgregarTurnstile()                               // N3: captcha del registro y del cupo fundador
    .AddValidatorsFromAssemblyContaining<ValidadorVerificarCorreo>()
    .AddProblemDetails(o =>                           // RFC 7807 en todos los errores:
    {
        IdDePeticion.Configurar(o);                   //   con idPeticion
        TextosEnCastellano.Configurar(o);             //   y sin titulos de fabrica en ingles
    })
    .AddEndpointsApiExplorer()
    .AddSwaggerGen();

// El registro de la consola muestra los ambitos: asi cada linea lleva el IdPeticion de la
// peticion que la escribio (ver IdDePeticion). En una sola linea, para que buscar el
// identificador en los registros de Render devuelva el mensaje entero y no solo el ambito.
constructor.Logging.AddSimpleConsole(opciones =>
{
    opciones.IncludeScopes = true;
    opciones.SingleLine = true;
});

// Los enums viajan como TEXTO, no como numero.
//
// Con el serializador por omision, EstadoPerfil.Publicado sale como `"estado": 1`, y la
// pantalla tendria que mantener una tabla de numeros que se desalinea en silencio el dia
// que alguien reordene el enum o inserte un valor en medio. La base ya los guarda como
// texto (HasConversion<string> en el contexto), asi que esto hace coincidir las dos
// puntas. Lo encontro la prueba del camino completo de CU-03 al leer "estado".
constructor.Services.ConfigureHttpJsonOptions(opciones =>
    opciones.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Un cuerpo que no se puede leer (JSON roto, un valor de enum que no existe) es un 400.
//
// ASP.NET lo hace asi en produccion, pero en DESARROLLO lanza la excepcion en vez de
// responder, y el manejador global la vuelve un 500. Las pruebas corren en Development, asi
// que ahi un cuerpo ilegible daba 500 mientras en produccion daria 400: dos aplicaciones
// distintas. Lo encontro la prueba de "tipo de credencial que no existe". Se fija aqui para que
// el comportamiento sea el mismo en todos los entornos.
constructor.Services.Configure<Microsoft.AspNetCore.Routing.RouteHandlerOptions>(
    opciones => opciones.ThrowOnBadRequest = false);

var app = constructor.Build();

// En Render la cultura es la invariante y FluentValidation responderia en ingles. Si la maquina
// ni siquiera tiene datos de idioma (modo de globalizacion invariante), la API arranca igual y
// lo dice: un texto en ingles no puede costar la API entera.
if (!TextosEnCastellano.FijarIdiomaDeValidacion())
    app.Logger.LogWarning(
        "Sin datos de idioma (globalizacion invariante): los mensajes de validacion saldran en ingles.");

// Registrar el resolvedor de nombres en castellano para FluentValidation.
TextosEnCastellano.ConfigurarResolvedor();

// Se valida DESPUES de Build y con app.Configuration: ahi ya estan todas las fuentes
// (variables de entorno de Render, y los ajustes que inyectan las pruebas). Falla antes de
// *Diseño original: Key Vault con identidad administrada. Desplegado: variables de entorno
// de Render, porque no documentado.
// abrir ningun puerto. Todo lo que no sea Development se trata como produccion.
// Turnstile: el secreto se exige SOLO en Production (no en Staging ni en pruebas): un olvido en el
// despliegue dejaria el captcha apagado sin que nadie se entere.
ValidacionDeArranque.Exigir(
    app.Configuration,
    esProductivo: !app.Environment.IsDevelopment(),
    exigirSecretoCaptcha: app.Environment.IsProduction());

// P-11: sin el secreto de origen la API arranca igual, pero que quede escrito en el registro.
if (SecretoDeOrigen.Advertencia(app.Configuration, esProductivo: !app.Environment.IsDevelopment()) is { } aviso)
    app.Logger.LogWarning("{Aviso}", aviso);

// N3: sin el secreto de Turnstile el registro y el cupo fundador no piden captcha. Se advierte.
if (Turnstile.Advertencia(app.Configuration, esProductivo: !app.Environment.IsDevelopment()) is { } avisoCaptcha)
    app.Logger.LogWarning("{Aviso}", avisoCaptcha);

// `dotnet Zass.Api.dll --migrar`: aplica migraciones y termina (ver Migrador).
if (Migrador.Solicitado(args))
    return await Migrador.AplicarAsync(app.Services, app.Logger);

// Lo PRIMERO: el HSTS, la redireccion a HTTPS y el limitador de tasa tienen que ver ya la IP
// y el esquema reales del visitante. Sin proxies configurados no hace nada.
app.UsarProxiesDeConfianza(app.Configuration);

// Antes del manejador de excepciones: su linea de error tambien lleva el identificador.
app.UsarIdDePeticion();

// El orden importa: las cabeceras primero, para que acompanen incluso a una respuesta
// de error o de limite de tasa.
app.UsarCabecerasDeSeguridad();
// Lo que la sesion ve no lo guarda ningun cache, salvo que el endpoint diga otra cosa.
app.UsarCacheControlPrivado();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (exigirHttps)
{
    // HSTS le dice al navegador que no vuelva a intentar en claro. En desarrollo
    // tambien: asi el comportamiento es el mismo que vera un usuario.
    app.UseHsts();
    app.UseHttpsRedirection();
}

// P-11: con Zass:SecretoDeOrigen, lo que no llega por la Function de Cloudflare recibe 403.
// Despues de las cabeceras y del HSTS (el 403 las lleva); antes del limitador y los endpoints.
// Sin la opcion no registra nada.
app.UsarSecretoDeOrigen(app.Configuration);

app.UseAuthentication();
// Despues de la autenticacion: con sesion el limite es por cuenta, y sin ella por IP.
app.UseRateLimiter();
app.UseAuthorization();
// ES-2: cuentas sin los datos del registro completo. Despues de la autorizacion: necesita al
// usuario ya autenticado y responde 428 antes de que el endpoint haga nada.
app.UsarFiltroDatosDeCuenta();
app.UseAntiforgery();
// Lo ultimo antes de los endpoints: lo rechazado por limite o por permiso no despierta a la base.
app.UsarPulsoDeUso();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapearIdentidad();
app.MapearCatalogo();
app.MapearGeografia();
app.MapearBusqueda();
app.MapearMapaDelSitio();
app.MapearCredenciales();
app.MapearArchivos();                                  // API-72, API-72-quitar, API-73 (JQ-9)
app.MapearSalud();                                   // /api/salud/lista (readiness)

app.MapearAgenda();                                    // ANCLAJE MOD-06 Agenda

app.MapearResenas();
app.MapearSuscripciones();                               // API-66 a API-70 (S7 suscripciones y pagos)

app.MapearVerificacion();
app.MapearAuditoria();
app.MapearIndicadores();                               // API-60 (JQ-14)

app.MapearMetricas();                                  // MI-METRICAS (JQ-8)
app.MapearNotificaciones();                             // API-45 y su baja y clave (ES-3, push)
app.MapearTarjetas();                                  // API-54 /t/{segmento} (CS-18)

// Sonda de vida. Sin sesion y con el limite publico: tambien es un endpoint.
app.MapGet("/api/salud", () => Results.Ok(new { estado = "vivo" }))
   .RequireRateLimiting(Tasa.Publico);

app.Run();
return 0;

/// <summary>
/// Publico para que las pruebas puedan levantar la aplicacion entera con
/// WebApplicationFactory y pedirle por HTTP de verdad.
/// </summary>
public partial class Program;
