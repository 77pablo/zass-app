using System.Security.Claims;
using Zass.Api.Configuracion;
using Zass.Aplicacion.Suscripciones;

namespace Zass.Api.Endpoints;

/// <summary>API-90. El cuerpo de crear un cupon.</summary>
public sealed record CrearCuponHttpCmd(string? Codigo, int Porcentaje, DateTime? VenceEn, string? Descripcion);

/// <summary>API-91. Encender o apagar un cupon.</summary>
public sealed record CambiarActivoCuponHttpCmd(bool Activo);

/// <summary>
/// JQ-28 · TBL-34. Los cupones desde el panel interno: solo el rol `administrador`, con CSRF y
/// tasa sensible. Listar (API-89), crear (API-90) y activar o desactivar (API-91). No hay
/// borrar, a proposito: un cupon que ya se canjeo tiene que seguir existiendo.
///
/// El canje y el cobro no pasan por aqui (MOD-13, ServicioCobros).
/// </summary>
public static class EndpointsCupones
{
    public static void MapearInternoCupones(IEndpointRouteBuilder app)
    {
        var grupo = app.MapGroup("/api/interno");
        grupo.RequireAuthorization(Politicas.Administrador);
        grupo.AddEndpointFilter<FiltroCsrf>();
        grupo.RequireRateLimiting(Tasa.Sensible);

        // API-89 - Todos los cupones, activos o no.
        grupo.MapGet("/cupones", async (IServicioCuponesInternos cupones, CancellationToken ct) =>
                Results.Ok(await cupones.ListarAsync(ct)))
            .WithName("API-89");

        // API-90 - Crear un cupon. Porcentaje 1..100 y vencimiento obligatorio y futuro.
        grupo.MapPost("/cupones", async (
                CrearCuponHttpCmd cmd, IServicioCuponesInternos cupones, ClaimsPrincipal quien, HttpContext http) =>
            {
                var usuarioId = quien.UsuarioId();
                if (usuarioId is null) return Results.Unauthorized();

                var r = await cupones.CrearAsync(
                    new CrearCuponCmd(cmd.Codigo, cmd.Porcentaje, cmd.VenceEn, cmd.Descripcion),
                    usuarioId.Value, http.Connection.RemoteIpAddress?.ToString(), http.RequestAborted);
                return r.Exito
                    ? Results.Created($"/api/interno/cupones/{r.Valor!.Codigo}", r.Valor)
                    : Respuestas.Problema(r);
            })
            .WithName("API-90");

        // API-91 - Activar o desactivar. Pedir el estado que ya tiene no cambia nada.
        grupo.MapPost("/cupones/{codigo}/activo", async (
                string codigo, CambiarActivoCuponHttpCmd cmd, IServicioCuponesInternos cupones,
                ClaimsPrincipal quien, HttpContext http) =>
            {
                var usuarioId = quien.UsuarioId();
                if (usuarioId is null) return Results.Unauthorized();

                return Respuestas.DeResultado(await cupones.CambiarActivoAsync(
                    codigo, cmd.Activo, usuarioId.Value, http.Connection.RemoteIpAddress?.ToString(),
                    http.RequestAborted));
            })
            .WithName("API-91");
    }
}
