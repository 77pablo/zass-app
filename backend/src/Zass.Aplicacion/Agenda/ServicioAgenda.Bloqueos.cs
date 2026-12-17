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
    // ------------------------------------------------------------- CS-11 Bloquear fecha

    public async Task<Resultado<BloqueoDto>> BloquearFechaAsync(
        BloquearFechaCmd cmd, CancellationToken ct = default)
    {
        if (cmd.HastaEn <= cmd.DesdeEn)
            return Resultado.Falla<BloqueoDto>(Fallas.Validacion,
                "El fin del bloqueo tiene que ser posterior al inicio.");
        if (cmd.Motivo is { Length: > LargoMaximoMotivo })
            return Resultado.Falla<BloqueoDto>(Fallas.Validacion,
                $"El motivo no puede superar los {LargoMaximoMotivo} caracteres.");

        var bloqueo = new BloqueoAgenda
        {
            PerfilPrestadorId = cmd.PerfilPrestadorId,
            DesdeEn = cmd.DesdeEn,
            HastaEn = cmd.HastaEn,
            Motivo = string.IsNullOrWhiteSpace(cmd.Motivo) ? null : cmd.Motivo.Trim(),
        };
        _repo.AgregarBloqueo(bloqueo);

        // El motivo es privado y puede decir por qué alguien no trabaja ese día: no va al
        // registro de auditoría, solo las fechas.
        _auditor.Registrar(Auditar.Entrada(
            "bloquear_agenda", "bloqueo_agenda", bloqueo.Id, _reloj.Ahora,
            actorId: null, contexto: new { cmd.DesdeEn, cmd.HastaEn }));
        await _trabajo.GuardarAsync(ct);

        return Resultado.Ok(new BloqueoDto(
            bloqueo.Id, bloqueo.DesdeEn, bloqueo.HastaEn, bloqueo.Motivo));
    }

    public async Task<IReadOnlyList<BloqueoDto>> MisBloqueosAsync(
        Guid perfilPrestadorId, CancellationToken ct = default)
    {
        var vigentes = await _repo.BloqueosVigentesDeAsync(perfilPrestadorId, _reloj.Ahora, ct);
        return vigentes.Select(b => new BloqueoDto(b.Id, b.DesdeEn, b.HastaEn, b.Motivo)).ToList();
    }

    public async Task<Resultado<bool>> QuitarBloqueoAsync(
        Guid perfilPrestadorId, Guid bloqueoId, CancellationToken ct = default)
    {
        var bloqueo = await _repo.BloqueoDeAsync(perfilPrestadorId, bloqueoId, ct);
        if (bloqueo is null)
            return Resultado.Falla<bool>(Fallas.NoEncontrado, "Ese bloqueo no existe.");

        _repo.QuitarBloqueo(bloqueo);

        // Igual que al crearlo: solo las fechas, nunca el motivo.
        _auditor.Registrar(Auditar.Entrada(
            "desbloquear_agenda", "bloqueo_agenda", bloqueo.Id, _reloj.Ahora,
            actorId: null, contexto: new { bloqueo.DesdeEn, bloqueo.HastaEn }));
        await _trabajo.GuardarAsync(ct);

        return Resultado.Ok(true);
    }
}
