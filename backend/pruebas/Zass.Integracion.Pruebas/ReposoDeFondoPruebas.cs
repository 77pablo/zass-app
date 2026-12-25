using Microsoft.Extensions.DependencyInjection;
using Zass.Infraestructura.Fondo;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// Que la base pueda dormir cuando nadie usa ZASS. En diciembre de 2026 tres trabajos de fondo y
/// la sonda de Render la mantuvieron despierta sin parar hasta agotar la cuota de Neon.
/// </summary>
public class ReposoDeFondoPruebas
{
    private static readonly DateTime Las10y10 = new(2026, 12, 25, 10, 10, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Reposo = TimeSpan.FromMinutes(30);

    private static double Segundos(int minimo, TimeSpan reposo, DateTime? proximo = null, int fallos = 0) =>
        CicloDeFondo.Espera(Las10y10, TimeSpan.FromSeconds(minimo), reposo, proximo, fallos).TotalSeconds;

    /// <summary>Candado con literal: si el reposo baja de 5 min, Neon no alcanza a suspender.</summary>
    [Fact]
    public void Por_omision_el_reposo_es_de_30_minutos() =>
        Assert.Equal(1800, new OpcionesFondo().ReposoSegundos);

    [Fact]
    public void Sin_nada_pendiente_todos_despiertan_juntos_en_la_media_hora()
    {
        Assert.Equal(1200, Segundos(10, Reposo));    // push
        Assert.Equal(1200, Segundos(15, Reposo));    // correo
        Assert.Equal(1200, Segundos(300, Reposo));   // planificador
    }

    [Fact]
    public void Lo_que_vence_antes_adelanta_el_despertar_pero_nunca_bajo_el_minimo()
    {
        Assert.Equal(60, Segundos(15, Reposo, Las10y10.AddSeconds(60)));
        Assert.Equal(15, Segundos(15, Reposo, Las10y10.AddSeconds(2)));
        Assert.Equal(15, Segundos(15, Reposo, Las10y10.AddHours(-1)));
        Assert.Equal(1200, Segundos(15, Reposo, Las10y10.AddHours(5)));
    }

    [Fact]
    public void Tras_fallar_se_reintenta_pronto_y_cada_vez_mas_espaciado()
    {
        Assert.Equal(15, Segundos(15, Reposo, fallos: 1));
        Assert.Equal(30, Segundos(15, Reposo, fallos: 2));
        Assert.Equal(60, Segundos(15, Reposo, fallos: 3));
        Assert.Equal(1800, Segundos(15, Reposo, fallos: 500));
    }

    [Fact]
    public void Con_reposo_cero_vuelve_el_sondeo_fijo()
    {
        Assert.Equal(15, Segundos(15, TimeSpan.Zero));
        Assert.Equal(15, Segundos(15, TimeSpan.Zero, fallos: 9));
    }

    [Fact]
    public async Task En_reposo_no_da_vueltas_y_un_pulso_lo_despierta_enseguida()
    {
        var pulso = new Pulso();
        var vueltas = 0;
        using var fin = new CancellationTokenSource();
        // Reloj fijo a las 10:10 y mínimo de 20 ms: sin reposo daría decenas de vueltas.
        var ciclo = CicloDeFondo.CorrerAsync(
            _ => { Interlocked.Increment(ref vueltas); return Task.FromResult(new Vuelta()); },
            pulso, TimeSpan.FromMilliseconds(20), Reposo, () => Las10y10, fin.Token);

        await Task.Delay(1000);
        Assert.Equal(1, Volatile.Read(ref vueltas));

        pulso.Marcar();
        await HastaAsync(() => Volatile.Read(ref vueltas) == 2);
        await Task.Delay(300);
        Assert.Equal(2, Volatile.Read(ref vueltas));   // un pulso, una vuelta

        fin.Cancel();
        await ciclo;   // termina limpio al apagarse
    }

    [Fact]
    public async Task Un_pulso_que_llega_MIENTRAS_trabaja_no_se_pierde()
    {
        var pulso = new Pulso();
        var vueltas = 0;
        using var fin = new CancellationTokenSource();
        var ciclo = CicloDeFondo.CorrerAsync(
            _ =>
            {
                if (Interlocked.Increment(ref vueltas) == 1) pulso.Marcar();
                return Task.FromResult(new Vuelta());
            },
            pulso, TimeSpan.FromMilliseconds(20), Reposo, () => Las10y10, fin.Token);

        await HastaAsync(() => Volatile.Read(ref vueltas) == 2);
        fin.Cancel();
        await ciclo;
    }

    [Fact]
    public async Task Usar_la_API_despierta_a_los_trabajos_pero_la_sonda_de_Render_no()
    {
        using var app = new Aplicacion();
        using var cliente = app.CreateClient();
        var pulsos = app.Services.GetRequiredService<PulsosDeFondo>();

        var (uso, avisos) = (pulsos.Uso.Marca, pulsos.Avisos.Marca);
        (await cliente.GetAsync("/api/salud")).EnsureSuccessStatusCode();
        await cliente.GetAsync("/api/salud/lista");
        await cliente.GetAsync("/api/esto-no-existe");
        Assert.Equal((uso, avisos), (pulsos.Uso.Marca, pulsos.Avisos.Marca));

        (await cliente.GetAsync("/api/rubros")).EnsureSuccessStatusCode();
        await HastaAsync(() => pulsos.Uso.Marca == uso + 1 && pulsos.Avisos.Marca == avisos + 1);
    }

    private static async Task HastaAsync(Func<bool> condicion)
    {
        for (var i = 0; i < 500 && !condicion(); i++) await Task.Delay(20);
        Assert.True(condicion(), "no ocurrió en 10 segundos");
    }
}
