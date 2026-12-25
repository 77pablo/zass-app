using Zass.Aplicacion.Catalogo;
using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Puertos;
using Zass.Aplicacion.Suscripciones;
using Zass.Dominio.Agenda;
using Zass.Dominio.Comun;
using Zass.Dominio.Reputacion;

namespace Zass.Aplicacion.Agenda;

public sealed partial class ServicioAgenda : IServicioAgenda
{
    // ------------------------------------------------------------- CS-12: asistencia

    public Task<Resultado<CitaDto>> RegistrarAsistenciaAsync(
        Guid citaId, AutorDeCambio autor, bool asistio, CancellationToken ct = default) =>
        _trabajo.EnTransaccionAsync(async t =>
        {
            var cita = await _repo.CitaParaCambioAsync(citaId, t);

            // Solo el prestador, y el buscador recibe el MISMO 404 que un desconocido. Es la
            // defensa que cierra CU-16: si el buscador pudiera marcar «asistió», bastaría
            // agendar y automarcar para fabricar elegibilidad de reseña.
            if (QuienEs(cita, autor) is not Papel.Prestador)
                return Resultado.Falla<CitaDto>(Fallas.NoEncontrado, "Esa cita no existe.");

            var anterior = cita!.Estado;
            // `asistio: false` ya no es «no pasó nada»: es el prestador acusando al CLIENTE.
            // Si el buscador ya lo reportó a él, cualquiera de las dos respuestas lo contradice:
            // la cita queda en disputa, y solo dentro del plazo.
            var r = cita.Estado == EstadoCita.NoAsistio
                    && cita.QuienFalto is FaltaEnCita.Prestador or FaltaEnCita.Discrepancia
                ? cita.ResponderFalta(_reloj.Ahora)
                : asistio
                    ? cita.RegistrarAsistencia()
                    : cita.AcusarInasistencia(FaltaEnCita.Cliente);
            if (!r.Exito) return Resultado.Falla<CitaDto>(r.Codigo!, r.Mensaje!);

            // T9/T10: el bloque pasa a vencido, no vuelve a estar libre: la hora ya ocurrió.
            cita.BloqueHorario?.Vencer();
            await CerrarCambioAsync(
                cita, anterior, TipoCambio.Asistencia, autor, null, false, _reloj.Ahora, t);
            return Resultado.Ok(ADto(cita, nueva: false));
        }, ct);

    /// <summary>
    /// La otra mitad de T10 (decisión de Pablo, 11-nov-2026): el CLIENTE dice que el prestador
    /// no llegó.
    ///
    /// No hay un parámetro para decir a quién se acusa, y eso ES la regla: quien llama no elige,
    /// se deduce de su papel en la cita. Acusarse a uno mismo, o acusar en nombre del otro, no
    /// es algo que haya que rechazar: es algo que no se puede ni escribir.
    ///
    /// Esto NO abre el agujero que cierra la guarda de arriba. Marcar que el prestador faltó
    /// habilita una reseña LIMITADA sobre el plantón (CU-16 4C); no fabrica la reseña de
    /// servicio, que sigue necesitando que el prestador marque «asistió» o que pasen las 72 h.
    /// </summary>
    public Task<Resultado<CitaDto>> AcusarAusenciaDelPrestadorAsync(
        Guid citaId, AutorDeCambio autor, CancellationToken ct = default) =>
        _trabajo.EnTransaccionAsync(async t =>
        {
            var cita = await _repo.CitaParaCambioAsync(citaId, t);

            if (QuienEs(cita, autor) is not Papel.Buscador)
                return Resultado.Falla<CitaDto>(Fallas.NoEncontrado, "Esa cita no existe.");

            var anterior = cita!.Estado;
            var sinReportar = cita.QuienFalto == FaltaEnCita.Nadie;
            // Desde `realizada` (72 h sin marcar) el buscador aún puede reportar dentro de la
            // ventana de 7 días (spec 3.1). Fuera de ahí, la regla de siempre.
            var r = cita.Estado == EstadoCita.Realizada && cita.BloqueHorario is { } bloque
                ? cita.AcusarInasistenciaTardia(FaltaEnCita.Prestador, _reloj.Ahora, bloque.FinEn)
                : cita.AcusarInasistencia(FaltaEnCita.Prestador);
            if (!r.Exito) return Resultado.Falla<CitaDto>(r.Codigo!, r.Mensaje!);

            cita.BloqueHorario?.Vencer();
            var ahora = _reloj.Ahora;
            // Solo el primer reporte avisa: es el que abre el plazo para responder. Repetirlo, o
            // contestar a la acusación del prestador, no le deja nada nuevo que hacer.
            if (sinReportar)
                AvisarAlPrestador(cita, TipoNotificacion.FaltaReportada,
                    "Reportaron que no llegaste a una cita", $"falta-reportada:{cita.Id}", ahora);
            await CerrarCambioAsync(
                cita, anterior, TipoCambio.Asistencia, autor, null, false, ahora, t);
            return Resultado.Ok(ADto(cita, nueva: false));
        }, ct);

    /// <summary>
    /// Decisión de Pablo (24-dic-2026): el buscador confirma que el servicio se hizo y puede
    /// reseñar de inmediato. A cambio ya no puede reportar que el prestador no llegó.
    /// </summary>
    public Task<Resultado<CitaDto>> ConfirmarServicioAsync(
        Guid citaId, AutorDeCambio autor, CancellationToken ct = default) =>
        _trabajo.EnTransaccionAsync(async t =>
        {
            var cita = await _repo.CitaParaCambioAsync(citaId, t);

            if (QuienEs(cita, autor) is not Papel.Buscador)
                return Resultado.Falla<CitaDto>(Fallas.NoEncontrado, "Esa cita no existe.");

            var r = cita!.ConfirmarServicio();
            if (!r.Exito) return Resultado.Falla<CitaDto>(r.Codigo!, r.Mensaje!);

            if (!cita.ServicioConfirmado)
                await CerrarCambioAsync(
                    cita, cita.Estado, TipoCambio.ServicioConfirmado, autor, null, false, _reloj.Ahora, t);
            return Resultado.Ok(ADto(cita, nueva: false));
        }, ct);

    /// <summary>
    /// La cola interna de revisión. Hoy no la consume ninguna pantalla —el panel interno no
    /// existe todavía— pero la consulta vive aquí y no en un comentario, para que quien
    /// construya ese panel no tenga que volver a decidir qué es «una cita en disputa».
    /// </summary>
    public Task<IReadOnlyList<Cita>> CitasEnDisputaAsync(
        int maximo = MaximoPorPasada, CancellationToken ct = default) =>
        _repo.CitasEnDisputaAsync(maximo, ct);
}
