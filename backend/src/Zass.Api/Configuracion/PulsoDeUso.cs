using Zass.Infraestructura.Fondo;

namespace Zass.Api.Configuracion;

/// <summary>
/// Avisa a los trabajos de fondo de que alguien usó la API, para que un correo recién encolado
/// salga enseguida aunque estuvieran en reposo (ver <see cref="CicloDeFondo"/>).
/// </summary>
public static class PulsoDeUso
{
    public static IApplicationBuilder UsarPulsoDeUso(this IApplicationBuilder app)
    {
        var pulsos = app.ApplicationServices.GetRequiredService<PulsosDeFondo>();
        return app.Use(async (contexto, siguiente) =>
        {
            try
            {
                await siguiente();
            }
            finally
            {
                // DESPUÉS del endpoint: lo que encoló ya está confirmado en la base. Las sondas de
                // salud no cuentan (Render pregunta cada pocos segundos y no dejaría dormir a la
                // base), y las rutas que no existen tampoco (robots probando direcciones).
                if (contexto.GetEndpoint() is not null
                    && !contexto.Request.Path.StartsWithSegments("/api/salud", StringComparison.OrdinalIgnoreCase))
                    pulsos.MarcarUso();
            }
        });
    }
}
