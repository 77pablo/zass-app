using System.Threading.RateLimiting;
using Zass.Dominio.Identidad;

namespace Zass.Api.Configuracion;

/// <summary>
/// Tope de intentos contra UN correo desde UNA IP, en los endpoints sin sesion que lo reciben
/// (entrar, recuperar la contrasena, reenviar la verificacion).
///
/// <para>
/// El limite por IP del grupo A tuvo que subir porque las redes moviles comparten direccion. Sin
/// este tope, una sola IP alcanzaria los fallos que bloquean una cuenta ajena
/// (ServicioSesion.IntentosParaBloquear) y podria adivinar contrasenas mucho mas rapido. Con el,
/// contra una misma cuenta todo sigue como antes: 5 cada 15 minutos por IP.
/// </para>
///
/// <para>
/// La clave usa el correo canonico: escribir el mismo buzon con puntos o con alias no da un cupo
/// nuevo. El contador es comun a los tres endpoints y vive en memoria, igual que los demas.
/// </para>
/// </summary>
public sealed class LimitePorCorreo(int permitidas, TimeSpan ventana) : IDisposable
{
    private readonly PartitionedRateLimiter<(string Ip, string Correo)> _limitador =
        PartitionedRateLimiter.Create<(string Ip, string Correo), (string, string)>(clave =>
            RateLimitPartition.GetFixedWindowLimiter(clave, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitidas,
                Window = ventana,
                QueueLimit = 0,
            }));

    public bool Permite(string? ip, string correo)
    {
        using var permiso = _limitador.AttemptAcquire((ip ?? "desconocida", Correos.Canonico(correo)));
        return permiso.IsAcquired;
    }

    public void Dispose() => _limitador.Dispose();
}

public static class ExtensionLimitePorCorreo
{
    /// <summary>Va DESPUES de ConValidacion: un cuerpo invalido no gasta el cupo de nadie.</summary>
    public static RouteHandlerBuilder ConLimitePorCorreo<T>(
        this RouteHandlerBuilder ruta, Func<T, string> correo) where T : class =>
        ruta.AddEndpointFilter(async (contexto, siguiente) =>
        {
            var http = contexto.HttpContext;
            var cuerpo = contexto.Arguments.OfType<T>().FirstOrDefault();
            if (cuerpo is not null
                && !http.RequestServices.GetRequiredService<LimitePorCorreo>()
                    .Permite(http.Connection.RemoteIpAddress?.ToString(), correo(cuerpo)))
            {
                await ConfiguracionDeSeguridad.ResponderDemasiadasAsync(http, http.RequestAborted);
                return Results.Empty;
            }

            return await siguiente(contexto);
        });
}
