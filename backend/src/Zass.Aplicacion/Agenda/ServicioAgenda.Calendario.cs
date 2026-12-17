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
    // ------------------------------------------------------------- CU-12 pasos 2-4: el calendario

    public async Task<Resultado<CalendarioDto>> BloquesLibresAsync(
        Guid prestadorServicioId, DateTime desde, DateTime hasta, CancellationToken ct = default)
    {
        var oferta = await _catalogo.DatosDePrestadorServicioAsync(prestadorServicioId, ct);
        if (!oferta.Exito || oferta.Valor is null || !oferta.Valor.Activo)
            return Resultado.Falla<CalendarioDto>(Fallas.NoEncontrado, "Ese servicio no existe.");
        var o = oferta.Valor;

        // Una agenda es pública solo si el perfil lo es. Un perfil en borrador o despublicado
        // no puede dar horas por una URL que alguien guardó.
        if (!await _identidad.PerfilPublicadoAsync(o.PerfilPrestadorId, ct))
            return Resultado.Falla<CalendarioDto>(Fallas.NoEncontrado, "Ese servicio no existe.");

        // RN-S6-10 y RN-S3-09: sin suscripción vigente no hay horas que mostrar. Antes el
        // calendario se pintaba igual, con horas que parecían libres, y el «no» llegaba recién
        // al confirmar (AgendarAsync, más abajo): quien elegía una hora se enteraba al final.
        //
        // La misma falla que al agendar, y no un 404: la ficha SÍ sigue visible (RN-S6-10), así
        // que decir «ese servicio no existe» sería mentir sobre algo que se está viendo.
        if (!await _suscripciones.EstaVigenteAsync(o.PerfilPrestadorId, ct))
            return Resultado.Falla<CalendarioDto>(Fallas.Conflicto,
                "Ese prestador no está recibiendo horas por ahora.");

        var ahora = _reloj.Ahora;
        if (hasta <= desde) hasta = desde.AddDays(SemanasDeVentana * 7);

        var bloques = await _repo.BloquesDeServicioAsync(prestadorServicioId, desde, hasta, ct);
        var bloqueos = await _repo.BloqueosDePrestadorAsync(o.PerfilPrestadorId, desde, hasta, ct);

        var dto = bloques
            .Where(b => b.InicioEn > ahora)
            .OrderBy(b => b.InicioEn)
            .Select(b => new BloqueDto(b.Id, b.InicioEn, b.FinEn, EstadoVisible(b, bloqueos, ahora)))
            .ToList();

        return Resultado.Ok(new CalendarioDto(
            o.Id, o.PerfilPrestadorId, o.Nombre, o.ModoAgenda, o.DuracionMinutos,
            AnticipacionMinimaHoras, dto));
    }

    /// <summary>
    /// Lo que se le dice a quien mira: `libre`, `ocupado` o `bloqueado`. Nunca con quién está
    /// ocupado (paso 3 de CU-12), y un bloque a menos de 2 horas se muestra como ocupado y no
    /// como libre: ofrecerlo para que el servidor lo rechace sería mentirle a quien elige.
    /// </summary>
    private static string EstadoVisible(
        BloqueHorario b, IReadOnlyList<BloqueoAgenda> bloqueos, DateTime ahora)
    {
        if (b.Estado == EstadoBloque.Bloqueado) return "bloqueado";
        if (bloqueos.Any(x => x.DesdeEn < b.FinEn && b.InicioEn < x.HastaEn)) return "bloqueado";
        if (b.Estado != EstadoBloque.Libre) return "ocupado";
        return b.AnticipacionHoras(ahora) >= AnticipacionMinimaHoras ? "libre" : "ocupado";
    }
}
