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
    // ------------------------------------------------------------- A-09: lo que mueve el tiempo

    public async Task<ResumenDeCitas> AvanzarPorElTiempoAsync(CancellationToken ct = default)
    {
        var ahora = _reloj.Ahora;

        var expiradas = await ProcesarAsync(
            await _repo.CitasPorExpirarAsync(ahora, MaximoPorPasada, ct), ct,
            (c, a) =>
            {
                // Se vuelve a mirar: mientras tanto el prestador pudo responder.
                if (c.Estado != EstadoCita.Solicitada || c.ExpiraEn is not { } l || a <= l) return null;
                var anterior = c.Estado;
                c.Rechazar();
                c.BloqueHorario?.Liberar();
                // Misma clave que el rechazo a mano: una cita se rechaza una sola vez, por el
                // prestador o por el reloj, y nunca salen dos avisos.
                AvisarRechazada(c, a);
                return (anterior, TipoCambio.Rechazo, "Sin respuesta del prestador en 24 horas");
            });

        var porAsistir = await ProcesarAsync(
            await _repo.CitasTerminadasAsync(ahora, MaximoPorPasada, ct), ct,
            (c, a) =>
            {
                if (c.Estado != EstadoCita.Confirmada || c.BloqueHorario is not { } b || b.FinEn > a) return null;
                var anterior = c.Estado;
                c.PasarAPendienteAsistencia();
                return (anterior, TipoCambio.Asistencia, "Pasó la hora de la cita");
            });

        var asumidas = await ProcesarAsync(
            await _repo.CitasSinAsistenciaAsync(ahora - PlazoParaMarcarAsistencia, MaximoPorPasada, ct), ct,
            (c, a) =>
            {
                if (c.Estado != EstadoCita.PendienteAsistencia || c.BloqueHorario is not { } b
                    || b.FinEn > a - PlazoParaMarcarAsistencia) return null;
                var anterior = c.Estado;
                c.AsumirRealizada();
                c.BloqueHorario?.Vencer();
                return (anterior, TipoCambio.Asistencia, "Sin asistencia marcada en 72 horas: se asume realizada");
            });

        var recordatorios = await RecordarAsync(
            await _repo.CitasPorRecordarAsync(ahora, MaximoPorPasada, ct), ct);

        return new ResumenDeCitas(expiradas, porAsistir, asumidas, recordatorios);
    }

    /// <summary>
    /// JQ-3. Una cita, una transaccion, como las transiciones; aqui no cambia el estado (ni
    /// Version ni CambioCita): solo se encolan avisos. Devuelve cuantos se encolaron.
    /// </summary>
    private async Task<int> RecordarAsync(IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        var encolados = 0;
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                encolados += await _trabajo.EnTransaccionAsync(async t =>
                {
                    var cita = await _repo.CitaParaCambioAsync(id, t);
                    if (cita?.BloqueHorario is not { } bloque) return 0;
                    var ahora = _reloj.Ahora;
                    var n = 0;
                    foreach (var tipo in RecordatoriosDeCita.Tipos)
                    {
                        if (!RecordatoriosDeCita.Corresponde(tipo, cita.Estado, bloque.InicioEn, cita.CreadaEn, ahora))
                            continue;
                        foreach (var (rol, destinatario) in new[]
                        {
                            (AvisosDeCita.RolBuscador, cita.BuscadorId),
                            (AvisosDeCita.RolPrestador, UsuarioDelPrestador(cita)),
                        })
                        {
                            var clave = RecordatoriosDeCita.Clave(tipo, cita.Id, rol);
                            if (await _avisos.ExisteAsync(clave, t)) continue;
                            Avisar(cita.Id, destinatario, rol, tipo,
                                tipo == TipoNotificacion.Recordatorio24h
                                    ? "Recordatorio de hora (24 h)" : "Recordatorio de hora (2 h)",
                                clave, ahora);
                            n++;
                        }
                    }
                    if (n > 0) await _trabajo.GuardarAsync(t);
                    return n;
                }, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException && EsConcurrencia(ex))
            {
                // La toma la pasada siguiente.
            }
        }
        return encolados;
    }

    /// <summary>
    /// Una cita, una transacción. Si una falla por concurrencia (alguien la tocó justo ahora) no
    /// tumba a las otras 199: queda para la pasada siguiente, que la verá ya cambiada.
    /// </summary>
    private async Task<int> ProcesarAsync(
        IReadOnlyList<Guid> ids, CancellationToken ct,
        Func<Cita, DateTime, (EstadoCita Anterior, TipoCambio Tipo, string Motivo)?> transicion)
    {
        var hechas = 0;
        foreach (var id in ids)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var ok = await _trabajo.EnTransaccionAsync(async t =>
                {
                    var cita = await _repo.CitaParaCambioAsync(id, t);
                    if (cita is null) return false;

                    var ahora = _reloj.Ahora;
                    if (transicion(cita, ahora) is not { } cambio) return false;

                    cita.Version++;
                    _repo.AgregarCambio(new CambioCita
                    {
                        CitaId = cita.Id,
                        Tipo = cambio.Tipo,
                        EstadoAnterior = cambio.Anterior,
                        EstadoNuevo = cita.Estado,
                        RealizadoPor = null,        // TBL-19: nulo si lo hizo el Planificador
                        Motivo = cambio.Motivo,
                        OcurridoEn = ahora,
                    });
                    await _trabajo.GuardarAsync(t);
                    return true;
                }, ct);
                if (ok) hechas++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException && EsConcurrencia(ex))
            {
                // La toma la pasada siguiente.
            }
        }
        return hechas;
    }

    /// <summary>
    /// La aplicación no conoce EF Core (una regla de arquitectura lo vigila), así que reconoce la
    /// excepción de concurrencia por su nombre.
    /// </summary>
    private static bool EsConcurrencia(Exception ex) =>
        ex.GetType().Name == "DbUpdateConcurrencyException";
}
