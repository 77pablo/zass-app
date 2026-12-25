using Zass.Dominio.Agenda;
using Zass.Dominio.Comun;

namespace Zass.Aplicacion.Pruebas.Agenda;

/// <summary>
/// Ventana de acusación posterior (spec 2026-12-23-faltas-y-asistencia, 3.1).
///
/// Una cita `realizada` sin falta registrada puede recibir la acusación del BUSCADOR contra el
/// prestador durante 7 días desde la hora de fin. El prestador no puede acusar desde `realizada`.
/// </summary>
public class VentanaDeAcusacionPruebas
{
    private static readonly DateTime FinEn = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    private static Cita CitaRealizada() => new()
    {
        Codigo = "ZS-TEST", Estado = EstadoCita.Realizada, QuienFalto = FaltaEnCita.Nadie,
    };

    [Fact]
    public void El_buscador_acusa_al_prestador_dentro_de_los_7_dias_y_la_cita_pasa_a_no_asistio()
    {
        var cita = CitaRealizada();

        var r = cita.AcusarInasistenciaTardia(FaltaEnCita.Prestador, FinEn.AddDays(7), FinEn);

        Assert.True(r.Exito);
        Assert.Equal(EstadoCita.NoAsistio, cita.Estado);
        Assert.Equal(FaltaEnCita.Prestador, cita.QuienFalto);
    }

    [Fact]
    public void Al_dia_8_la_acusacion_se_rechaza_y_la_cita_sigue_realizada()
    {
        var cita = CitaRealizada();

        var r = cita.AcusarInasistenciaTardia(FaltaEnCita.Prestador, FinEn.AddDays(7).AddMinutes(1), FinEn);

        Assert.False(r.Exito);
        Assert.Equal(EstadoCita.Realizada, cita.Estado);
        Assert.Equal(FaltaEnCita.Nadie, cita.QuienFalto);
    }

    [Fact]
    public void El_prestador_no_puede_acusar_al_cliente_desde_realizada()
    {
        var cita = CitaRealizada();

        var r = cita.AcusarInasistenciaTardia(FaltaEnCita.Cliente, FinEn.AddDays(1), FinEn);

        Assert.False(r.Exito);
        Assert.Equal(EstadoCita.Realizada, cita.Estado);
    }

    [Fact]
    public void Repetir_la_acusacion_dentro_de_la_ventana_no_cambia_nada()
    {
        var cita = CitaRealizada();
        cita.AcusarInasistenciaTardia(FaltaEnCita.Prestador, FinEn.AddDays(2), FinEn);

        var r = cita.AcusarInasistenciaTardia(FaltaEnCita.Prestador, FinEn.AddDays(3), FinEn);

        Assert.True(r.Exito);
        Assert.Equal(EstadoCita.NoAsistio, cita.Estado);
        Assert.Equal(FaltaEnCita.Prestador, cita.QuienFalto);
    }
}
