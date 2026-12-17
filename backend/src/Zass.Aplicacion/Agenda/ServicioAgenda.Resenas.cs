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
    // ------------------------------------------------------------- lo que consume MOD-11

    public async Task<Resultado<string>> ReenviarRecordatorioAsync(
        Guid citaId, Guid usuarioId, Guid? perfilPrestadorId, CancellationToken ct = default)
    {
        const int MaximoReenviosPorDia = 5;

        return await _trabajo.EnTransaccionAsync(async t =>
        {
            var ahora = _reloj.Ahora;
            var hoyChile = HoraDeChile.DiaLocal(ahora);

            // 1. Bloqueo de fila sobre la cita (patrón CC-01): SELECT ... FOR UPDATE
            var cita = await _repo.CitaParaReenviarAsync(citaId, t);
            if (cita is null)
                return Resultado.Falla<string>(Fallas.NoEncontrado, "La cita no existe.");

            // 2. Verificar que el usuario es parte de la cita (buscador o prestador)
            var esBuscador = cita.BuscadorId == usuarioId;
            var esPrestador = cita.PerfilPrestadorId == perfilPrestadorId;
            if (!esBuscador && !esPrestador)
                return Resultado.Falla<string>(Fallas.NoEncontrado, "La cita no existe.");

            // 3. Solo cita CONFIRMADA y FUTURA (la hora de inicio todavía no llega)
            if (cita.Estado != EstadoCita.Confirmada)
                return Resultado.Falla<string>(Fallas.Conflicto,
                    "Solo se puede reenviar el recordatorio de una cita confirmada.");

            if (cita.BloqueHorario is null || cita.BloqueHorario.InicioEn <= ahora)
                return Resultado.Falla<string>(Fallas.Conflicto,
                    "Solo se puede reenviar el recordatorio de una cita futura.");

            // 4. Contar reenvios del buscador (cada reenvio deja uno del buscador y uno del prestador)
            var prefijo = $"recordatorio-reenviado:{citaId}:{hoyChile:yyyy-MM-dd}:";
            var hechos = await _repo.ContarReenviosRecordatorioAsync(citaId, prefijo + "buscador:", t);
            if (hechos >= MaximoReenviosPorDia)
            {
                var manana = hoyChile.AddDays(1).ToString("dd 'de' MMMM", new System.Globalization.CultureInfo("es-CL"));
                return Resultado.Falla<string>(Fallas.Conflicto,
                    $"Ya se reenvió el recordatorio 5 veces hoy. Se puede volver a enviar mañana {manana}.");
            }

            // 5. Encolar DOS avisos con claves DISTINTAS
            var n = hechos + 1;
            var claveBuscador = prefijo + "buscador:" + n;
            var clavePrestador = prefijo + "prestador:" + n;
            var prestadorUsuarioId = cita.PerfilPrestador?.UsuarioId
                ?? throw new InvalidOperationException("La cita llegó sin su perfil de prestador.");

            _avisos.Encolar(new Notificacion
            {
                DestinatarioId = cita.BuscadorId,
                CitaId = citaId,
                Tipo = TipoNotificacion.Recordatorio24h,
                ClaveIdempotencia = claveBuscador,
                Asunto = "Recordatorio: tienes una hora en ZASS!",
                Cuerpo = CargaDeAviso.ConCampos((AvisosDeCita.CampoRol, AvisosDeCita.RolBuscador)),
                ProgramadaPara = ahora,
            });

            _avisos.Encolar(new Notificacion
            {
                DestinatarioId = prestadorUsuarioId,
                CitaId = citaId,
                Tipo = TipoNotificacion.Recordatorio24h,
                ClaveIdempotencia = clavePrestador,
                Asunto = "Recordatorio: tienes una hora agendada en ZASS!",
                Cuerpo = CargaDeAviso.ConCampos((AvisosDeCita.CampoRol, AvisosDeCita.RolPrestador)),
                ProgramadaPara = ahora,
            });

            // 6. Auditoria y UN solo GuardarAsync
            _auditor.Registrar(Auditar.Entrada(
                accion: "RecordatorioReenviado",
                entidad: "cita",
                entidadId: citaId,
                ahora: ahora,
                actorId: usuarioId,
                contexto: new { Reenvio = n, Dia = hoyChile.ToString("yyyy-MM-dd") }));

            await _trabajo.GuardarAsync(t);

            return Resultado<string>.Ok("Recordatorio reenviado a ambas partes.");
        }, ct);
    }

    public Task<bool> CitaRealizadaAsync(
        Guid buscadorId, Guid perfilPrestadorId, CancellationToken ct = default) =>
        _repo.HuboCitaRealizadaAsync(buscadorId, perfilPrestadorId, ct);
}
