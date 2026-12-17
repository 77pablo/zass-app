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
    // ------------------------------------------------------------- CU-13: responder

    public Task<Resultado<CitaDto>> ConfirmarAsync(
        Guid citaId, AutorDeCambio autor, CancellationToken ct = default) =>
        _trabajo.EnTransaccionAsync(async t =>
        {
            var (cita, falla) = await ParaResponderAsync(citaId, autor, t);
            if (falla is not null) return falla;

            var ahora = _reloj.Ahora;
            if (cita!.ExpiraEn is { } limite && ahora > limite)
                return Resultado.Falla<CitaDto>(Fallas.Conflicto,
                    "El plazo de 24 horas para responder ya pasó y la hora se liberó.");

            var anterior = cita.Estado;
            var r = cita.Confirmar();
            if (!r.Exito) return Resultado.Falla<CitaDto>(r.Codigo!, r.Mensaje!);

            AvisarAlBuscador(cita, TipoNotificacion.CitaConfirmada,
                "Tu hora quedó confirmada", ClaveConfirmada(cita, AvisosDeCita.RolBuscador), ahora);
            await CerrarCambioAsync(cita, anterior, TipoCambio.Confirmacion, autor, null, false, ahora, t);
            return Resultado.Ok(ADto(cita, nueva: false));
        }, ct);

    public Task<Resultado<CitaDto>> RechazarAsync(
        Guid citaId, AutorDeCambio autor, string? motivo, CancellationToken ct = default) =>
        _trabajo.EnTransaccionAsync(async t =>
        {
            var limpio = Limpiar(motivo);
            if (limpio is { Length: > LargoMaximoMotivo })
                return Resultado.Falla<CitaDto>(Fallas.Validacion,
                    $"El motivo no puede superar los {LargoMaximoMotivo} caracteres.");

            var (cita, falla) = await ParaResponderAsync(citaId, autor, t);
            if (falla is not null) return falla;

            var anterior = cita!.Estado;
            var r = cita.Rechazar();
            if (!r.Exito) return Resultado.Falla<CitaDto>(r.Codigo!, r.Mensaje!);

            // T4: la hora vuelve a estar disponible para quien sea.
            cita.BloqueHorario?.Liberar();
            var ahora = _reloj.Ahora;
            AvisarRechazada(cita, ahora);
            await CerrarCambioAsync(
                cita, anterior, TipoCambio.Rechazo, autor, limpio, false, ahora, t);
            return Resultado.Ok(ADto(cita, nueva: false));
        }, ct);
}
