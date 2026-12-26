namespace Zass.Infraestructura.Fondo;

/// <summary>Cómo terminó una vuelta de un trabajo de fondo.</summary>
/// <param name="HayMas">Quedó trabajo sin tomar: se repite sin esperar.</param>
/// <param name="Proximo">Cuándo vence lo siguiente que ya está en la cola, si se sabe.</param>
/// <param name="Fallo">La vuelta falló: se reintenta, cada vez más espaciado.</param>
public readonly record struct Vuelta(bool HayMas = false, DateTime? Proximo = null, bool Fallo = false);

/// <summary>
/// El ritmo de los trabajos de fondo, pensado para que la base pueda dormir.
///
/// <para>
/// Neon suspende la base tras 5 minutos sin consultas y cobra solo el tiempo despierta. Tres
/// trabajos preguntando cada 10 s, 15 s y 5 min no la dejaban dormir nunca, y en diciembre de
/// 2026 se agotó la cuota y cayó producción. Ahora, después de cada vuelta, se espera al menos
/// <c>minimo</c> (lo de siempre) y luego se queda en reposo hasta lo que ocurra primero: que
/// alguien use la API, que venza algo que ya se conoce, o que llegue el reposo.
/// </para>
///
/// El reposo cae en múltiplos exactos del reloj (:00 y :30 con 30 minutos), para que todos los
/// trabajos despierten a la base juntos y no uno detrás de otro.
/// </summary>
public static class CicloDeFondo
{
    public static async Task CorrerAsync(
        Func<CancellationToken, Task<Vuelta>> vuelta, Pulso pulso,
        TimeSpan minimo, TimeSpan reposo, Func<DateTime> ahora, CancellationToken ct)
    {
        var fallos = 0;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var vista = pulso.Marca;   // ANTES de trabajar: ver Pulso
                var v = await vuelta(ct);
                fallos = v.Fallo ? fallos + 1 : 0;
                if (v.HayMas) continue;

                await Task.Delay(minimo, ct);
                var resto = Espera(ahora(), minimo, reposo, v.Proximo, fallos) - minimo;
                if (resto > TimeSpan.Zero) await pulso.EsperarAsync(vista, resto, ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
    }

    /// <summary>
    /// Cuánto esperar como máximo desde el final de la vuelta. Nunca menos que
    /// <paramref name="minimo"/>; con <paramref name="reposo"/> en cero, siempre el mínimo.
    /// </summary>
    internal static TimeSpan Espera(
        DateTime ahora, TimeSpan minimo, TimeSpan reposo, DateTime? proximo, int fallos)
    {
        if (reposo <= minimo) return minimo;

        // Tras un fallo: el doble cada vez, con el reposo de tope. Un fallo pasajero se reintenta
        // pronto; uno permanente no mantiene la base despierta.
        if (fallos > 0)
        {
            var creciente = minimo * Math.Pow(2, Math.Min(fallos - 1, 20));
            return creciente < reposo ? creciente : reposo;
        }

        var espera = TimeSpan.FromTicks(reposo.Ticks - ahora.Ticks % reposo.Ticks);
        if (proximo is { } p && p - ahora < espera) espera = p - ahora;
        return espera > minimo ? espera : minimo;
    }
}
