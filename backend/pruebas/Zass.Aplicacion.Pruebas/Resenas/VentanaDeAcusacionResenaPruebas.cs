using Zass.Aplicacion.Resenas;
using Zass.Dominio.Agenda;
using Zass.Dominio.Comun;
using Zass.Dominio.Reputacion;

namespace Zass.Aplicacion.Pruebas.Resenas;

/// <summary>
/// Spec 2026-12-23-faltas-y-asistencia, 3.2: una cita `realizada` no habilita la reseña de
/// servicio mientras el buscador aún puede reportar que el prestador no llegó (7 días desde
/// la hora de fin). Cuando vence la ventana sin acusación, sí habilita.
/// </summary>
public class VentanaDeAcusacionResenaPruebas
{
    private static readonly DateTime Ahora = new(2026, 12, 23, 15, 0, 0, DateTimeKind.Utc);

    private static Contacto RealizadaConFinEn(DateTime finEn)
    {
        var inicio = finEn.AddHours(-1);
        var bloque = new BloqueHorario { InicioEn = inicio, FinEn = finEn };
        var cita = new Cita
        {
            Codigo = "ZS-TEST", Estado = EstadoCita.Realizada, QuienFalto = FaltaEnCita.Nadie,
            BloqueHorario = bloque,
        };
        return new Contacto
        {
            CitaId = cita.Id, Cita = cita, Origen = OrigenContacto.Cita,
            OcurridoEn = finEn,
        };
    }

    [Fact]
    public void Una_cita_realizada_dentro_de_la_ventana_no_habilita_la_resena_de_servicio()
    {
        // Terminó hace 1 día: el buscador aún puede reportar.
        var contacto = RealizadaConFinEn(Ahora.AddDays(-1));

        var r = ReglasDeResenas.EvaluarContacto(contacto, Ahora, null);

        Assert.False(r.Elegible);
        Assert.Equal(MotivoDeNoElegibilidad.VentanaDeAcusacionAbierta, r.Motivo);
        Assert.NotNull(r.PuedeDesde);
        Assert.Equal(Ahora.AddDays(-1).AddDays(7), r.PuedeDesde);
    }

    [Fact]
    public void Vencida_la_ventana_sin_acusacion_la_cita_realizada_habilita_la_resena_de_servicio()
    {
        // Terminó hace 8 días: la ventana ya cerró.
        var contacto = RealizadaConFinEn(Ahora.AddDays(-8));

        var r = ReglasDeResenas.EvaluarContacto(contacto, Ahora, null);

        Assert.True(r.Elegible);
        Assert.Equal(TipoResena.Servicio, r.Tipo);
    }

    /// <summary>
    /// El límite exacto: a los 7 días desde la hora de fin todavía no se reseña (la ventana
    /// incluye ese instante, igual que la acusación); un minuto después sí. Fija el `<=`.
    /// </summary>
    [Fact]
    public void A_los_7_dias_exactos_aun_no_se_reseña_y_un_minuto_despues_si()
    {
        var finEn = Ahora.AddDays(-7);
        var contacto = RealizadaConFinEn(finEn);

        var enElLimite = ReglasDeResenas.EvaluarContacto(contacto, finEn.AddDays(7), null);
        var unMinutoDespues = ReglasDeResenas.EvaluarContacto(contacto, finEn.AddDays(7).AddMinutes(1), null);

        Assert.False(enElLimite.Elegible);
        Assert.Equal(MotivoDeNoElegibilidad.VentanaDeAcusacionAbierta, enElLimite.Motivo);
        Assert.True(unMinutoDespues.Elegible);
    }

    /// <summary>Decisión de Pablo (24-dic-2026): quien confirma el servicio no espera los 7 días.</summary>
    [Fact]
    public void Si_el_buscador_confirmo_el_servicio_se_resena_de_inmediato()
    {
        var contacto = RealizadaConFinEn(Ahora.AddDays(-1));
        contacto.Cita!.Cambios.Add(new CambioCita
        {
            CitaId = contacto.Cita.Id, Tipo = TipoCambio.ServicioConfirmado,
            EstadoAnterior = EstadoCita.Realizada, EstadoNuevo = EstadoCita.Realizada, OcurridoEn = Ahora,
        });

        var r = ReglasDeResenas.EvaluarContacto(contacto, Ahora, null);

        Assert.True(r.Elegible);
        Assert.Equal(TipoResena.Servicio, r.Tipo);
    }

    /// <summary>
    /// El plantón espera la respuesta del prestador: 7 días escritos a mano, desde el reporte. En
    /// el instante exacto él todavía puede responder, así que todavía no se reseña.
    /// </summary>
    [Fact]
    public void La_resena_de_inasistencia_espera_a_que_venza_el_plazo_del_prestador()
    {
        var reporte = Ahora.AddDays(-7);
        var contacto = RealizadaConFinEn(Ahora.AddDays(-8));
        contacto.Cita!.Estado = EstadoCita.NoAsistio;
        contacto.Cita.QuienFalto = FaltaEnCita.Prestador;
        contacto.Cita.Cambios.Add(new CambioCita
        {
            CitaId = contacto.Cita.Id, Tipo = TipoCambio.Asistencia,
            EstadoAnterior = EstadoCita.Realizada, EstadoNuevo = EstadoCita.NoAsistio, OcurridoEn = reporte,
        });

        var enElLimite = ReglasDeResenas.EvaluarContacto(contacto, Ahora, null);
        var unMinutoDespues = ReglasDeResenas.EvaluarContacto(contacto, Ahora.AddMinutes(1), null);

        Assert.False(enElLimite.Elegible);
        Assert.Equal(MotivoDeNoElegibilidad.EsperandoRespuestaDelPrestador, enElLimite.Motivo);
        Assert.Equal(Ahora, enElLimite.PuedeDesde);
        Assert.True(unMinutoDespues.Elegible);
        Assert.Equal(TipoResena.Inasistencia, unMinutoDespues.Tipo);
    }
}
