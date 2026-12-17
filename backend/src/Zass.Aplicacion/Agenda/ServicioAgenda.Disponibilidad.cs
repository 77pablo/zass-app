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
    // ------------------------------------------------------------- CU-11 Publicar disponibilidad

    public async Task<IReadOnlyList<DisponibilidadDto>> MiDisponibilidadAsync(
        Guid perfilPrestadorId, CancellationToken ct = default)
    {
        var franjas = await _repo.DisponibilidadesDePrestadorAsync(perfilPrestadorId, ct);
        var ofrecidos = await _catalogo.ServiciosDePrestadorAsync(perfilPrestadorId, ct);

        // Se listan TODOS los servicios, también los que aún no tienen horario: la pantalla
        // tiene que poder mostrar «este servicio no tiene horas» y dejar definirlas.
        return ofrecidos
            .Select(s => new DisponibilidadDto(
                s.Id, s.Nombre, s.ModoAgenda,
                franjas
                    .Where(f => f.PrestadorServicioId == s.Id && f.Activa)
                    .OrderBy(f => f.DiaSemana).ThenBy(f => f.HoraInicio)
                    .Select(f => new FranjaDto(
                        f.Id, f.DiaSemana, f.HoraInicio, f.HoraFin, f.DuracionBloqueMin))
                    .ToList()))
            .ToList();
    }

    public async Task<Resultado<int>> DefinirDisponibilidadAsync(
        DefinirDisponibilidadCmd cmd, CancellationToken ct = default)
    {
        var oferta = await _catalogo.DatosDePrestadorServicioAsync(cmd.PrestadorServicioId, ct);
        if (!oferta.Exito || oferta.Valor is null)
            return Resultado.Falla<int>(Fallas.NoEncontrado, "Ese servicio no existe.");

        // 403 y 404 responden igual cuando distinguirlos filtraría información (api-rest.md):
        // el servicio de otro prestador no existe, desde aquí.
        if (oferta.Valor.PerfilPrestadorId != cmd.PerfilPrestadorId)
            return Resultado.Falla<int>(Fallas.NoEncontrado, "Ese servicio no existe.");

        foreach (var f in cmd.Franjas)
        {
            if (f.DiaSemana is < 1 or > 7)
                return Resultado.Falla<int>(Fallas.Validacion, "El día va de 1 (lunes) a 7 (domingo).");
            if (f.HoraFin <= f.HoraInicio)
                return Resultado.Falla<int>(Fallas.Validacion,
                    "La hora de término tiene que ser posterior a la de inicio.");
            if (f.DuracionBloqueMin <= 0)
                return Resultado.Falla<int>(Fallas.Validacion, "La duración del bloque tiene que ser positiva.");
            if ((f.HoraFin - f.HoraInicio).TotalMinutes < f.DuracionBloqueMin)
                return Resultado.Falla<int>(Fallas.Validacion,
                    $"La franja es más corta que un bloque de {f.DuracionBloqueMin} minutos.");
        }

        // R-4: dos franjas del mismo servicio no se solapan. Se comprueba en código porque el
        // mensaje tiene que decir CUÁLES, y la restricción de exclusión de la base no lo dice.
        var nuevas = cmd.Franjas
            .Select(f => new Disponibilidad
            {
                PerfilPrestadorId = cmd.PerfilPrestadorId,
                PrestadorServicioId = cmd.PrestadorServicioId,
                DiaSemana = f.DiaSemana,
                HoraInicio = f.HoraInicio,
                HoraFin = f.HoraFin,
                DuracionBloqueMin = f.DuracionBloqueMin,
                VigenteDesde = HoraDeChile.DiaLocal(_reloj.Ahora),
            })
            .ToList();

        for (var i = 0; i < nuevas.Count; i++)
            for (var j = i + 1; j < nuevas.Count; j++)
                if (nuevas[i].Solapa(nuevas[j]))
                    return Resultado.Falla<int>(Fallas.Validacion,
                        $"Dos franjas del día {nuevas[i].DiaSemana} se pisan: "
                        + $"{nuevas[i].HoraInicio:HH\\:mm}-{nuevas[i].HoraFin:HH\\:mm} y "
                        + $"{nuevas[j].HoraInicio:HH\\:mm}-{nuevas[j].HoraFin:HH\\:mm}.");

        var ahora = _reloj.Ahora;
        var hasta = ahora.AddDays(SemanasDeVentana * 7);

        return await _trabajo.EnTransaccionAsync(async t =>
        {
            // RN-S4-09: las reglas viejas se desactivan y sus bloques FUTUROS Y LIBRES se
            // quitan. Los reservados sobreviven, y con ellos las citas: por eso no se borra
            // la disponibilidad, que los bloques referencian.
            var anteriores = await _repo.DisponibilidadesDeServicioAsync(cmd.PrestadorServicioId, t);
            foreach (var vieja in anteriores.Where(d => d.Activa))
            {
                vieja.Activa = false;
                vieja.VigenteHasta = HoraDeChile.DiaLocal(ahora);
                await _repo.QuitarBloquesLibresDeAsync(vieja.Id, ahora, t);
            }

            foreach (var n in nuevas) _repo.AgregarDisponibilidad(n);
            await _trabajo.GuardarAsync(t);

            var generados = await GenerarBloquesAsync(
                cmd.PrestadorServicioId, nuevas, ahora, hasta, t);

            _auditor.Registrar(Auditar.Entrada(
                "definir_disponibilidad", "disponibilidad", cmd.PrestadorServicioId, ahora,
                contexto: new { franjas = nuevas.Count, bloques = generados }));
            await _trabajo.GuardarAsync(t);

            return Resultado.Ok(generados);
        }, ct);
    }

    /// <summary>
    /// De la regla a las instancias. Es idempotente: se consultan los inicios que ya existen y
    /// se omiten, porque el Planificador va a extender esta misma ventana cada noche y no debe
    /// duplicar lo de ayer.
    /// </summary>
    private async Task<int> GenerarBloquesAsync(
        Guid prestadorServicioId, IReadOnlyList<Disponibilidad> reglas,
        DateTime desde, DateTime hasta, CancellationToken ct)
    {
        var yaEstan = (await _repo.IniciosYaGeneradosAsync(prestadorServicioId, desde, hasta, ct))
            .ToHashSet();

        // Los dias se recorren en el calendario CHILENO, no en el UTC: a las 02:00 UTC del
        // martes en Chile todavia es lunes, y «lunes» es lo que el prestador publico.
        var nuevos = reglas
            .SelectMany(r => r.GenerarBloques(
                HoraDeChile.DiaLocal(desde), HoraDeChile.DiaLocal(hasta)))
            // Los dos bordes, y el de arriba hace falta: el generador recorre DIAS locales
            // completos, asi que el ultimo dia de la ventana entrega tambien los bloques
            // posteriores a la hora de corte. Sin este filtro, «8 semanas» eran 8 semanas y
            // tres bloques, y el numero crecia o no segun la hora a la que se guardara.
            .Where(b => b.InicioEn > desde && b.InicioEn <= hasta
                        && !yaEstan.Contains(b.InicioEn))
            .ToList();

        if (nuevos.Count == 0) return 0;
        _repo.AgregarBloques(nuevos);
        await _trabajo.GuardarAsync(ct);
        return nuevos.Count;
    }
}
