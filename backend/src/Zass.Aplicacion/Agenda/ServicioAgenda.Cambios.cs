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
    // ------------------------------------------------------------- CU-14: cambiar el plan

    public async Task<Resultado<CitaDto>> CancelarAsync(
        CancelarCitaCmd cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.ClaveIdempotencia))
            return Resultado.Falla<CitaDto>(Fallas.Validacion,
                "Falta la clave de idempotencia de la solicitud.");

        var motivo = Limpiar(cmd.Motivo);
        if (motivo is { Length: > LargoMaximoMotivo })
            return Resultado.Falla<CitaDto>(Fallas.Validacion,
                $"El motivo no puede superar los {LargoMaximoMotivo} caracteres.");

        return await _trabajo.EnTransaccionAsync(async t =>
        {
            var cita = await _repo.CitaParaCambioAsync(cmd.CitaId, t);
            var quien = QuienEs(cita, cmd.Autor);
            if (quien is Papel.Ninguno)
                return Resultado.Falla<CitaDto>(Fallas.NoEncontrado, "Esa cita no existe.");

            // CC-04 contra el DATO y no con una tabla aparte: si ya quedó cancelada, el
            // reintento devuelve lo mismo en vez de un conflicto. Un reintento de red no debe
            // producir un segundo aviso de cancelación (RN-S4-08).
            if (cita!.Estado == EstadoCita.Cancelada)
                return Resultado.Ok(ADto(cita, nueva: false));

            var ahora = _reloj.Ahora;
            var tardia = cita.EsTardia(ahora);

            // RN-S4-04 y TBL-19: en una cancelación tardía el motivo es obligatorio. Quien se
            // queda con la hora vacía a última hora merece saber por qué.
            if (tardia && motivo is null)
                return Resultado.Falla<CitaDto>(Fallas.ReglaDeNegocio,
                    "Faltan menos de 12 horas: escribe el motivo de la cancelación.");

            var anterior = cita.Estado;
            var r = cita.Cancelar();
            if (!r.Exito) return Resultado.Falla<CitaDto>(r.Codigo!, r.Mensaje!);

            cita.BloqueHorario?.Liberar();
            // JQ-3: un recordatorio de una hora que ya no existe es peor que ninguno. Va despues
            // de la ultima salida con Falla: si algo falla de aqui en adelante es por excepcion,
            // y la transaccion se deshace entera, anulacion incluida.
            await _avisos.AnularRecordatoriosAsync(cita.Id, t);

            // El aviso va a la OTRA parte: quien canceló ya lo sabe.
            if (quien is Papel.Buscador)
                AvisarAlPrestador(cita, TipoNotificacion.CitaCancelada,
                    "Se canceló una hora", $"cita-cancelada:{cita.Id}", ahora);
            else
                AvisarAlBuscador(cita, TipoNotificacion.CitaCancelada,
                    "Se canceló tu hora", $"cita-cancelada:{cita.Id}", ahora);
            await CerrarCambioAsync(
                cita, anterior, TipoCambio.Cancelacion, cmd.Autor, motivo, tardia, ahora, t);
            return Resultado.Ok(ADto(cita, nueva: false));
        }, ct);
    }

    public async Task<Resultado<CitaDto>> ReprogramarAsync(
        ReprogramarCitaCmd cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.ClaveIdempotencia))
            return Resultado.Falla<CitaDto>(Fallas.Validacion,
                "Falta la clave de idempotencia de la solicitud.");

        return await _trabajo.EnTransaccionAsync(async t =>
        {
            // CC-06: si algo imprevisto hace esperar, fallar rápido y con un mensaje claro.
            await _repo.FijarEsperaDeBloqueoAsync(EsperaDeBloqueo, t);

            var cita = await _repo.CitaParaCambioAsync(cmd.CitaId, t);
            var quien = QuienEs(cita, cmd.Autor);
            if (quien is Papel.Ninguno)
                return Resultado.Falla<CitaDto>(Fallas.NoEncontrado, "Esa cita no existe.");

            // RN-S1-02, igual que al agendar: mover la hora es pedir otra, y el buscador sin
            // correo verificado no la pide. Al prestador no se le exige aquí: es su agenda, y
            // publicar el perfil ya le pidió el correo verificado.
            if (quien is Papel.Buscador && !await PuedeAgendarAsync(cmd.Autor.UsuarioId, t))
                return Resultado.Falla<CitaDto>(Fallas.ReglaDeNegocio, MensajeSinVerificar);

            if (cita!.BloqueHorarioId == cmd.BloqueNuevoId)
                return Resultado.Falla<CitaDto>(Fallas.Validacion, "Esa es la misma hora que ya tienes.");

            // CC-04: el reintento devuelve la cita que ya nació de esta misma intención. Se
            // busca DESPUÉS de comprobar que la cita es de quien pide (antes, una clave ajena
            // devolvía la cita de otro a cualquiera), y solo vale la que nació de ESTA cadena:
            // la nacida es del mismo buscador y apunta a la misma primera cita.
            if (await _repo.CitaPorClaveAsync(cmd.ClaveIdempotencia, cita.BuscadorId, t) is { } carrera
                && carrera.CitaOrigenId == (cita.CitaOrigenId ?? cita.Id))
                return Resultado.Ok(ADto(carrera, nueva: false));
            if (await _repo.ClaveDeCitaUsadaAsync(cmd.ClaveIdempotencia, t))
                return ClaveAjena();

            if (cita.Estado != EstadoCita.Confirmada)
                return Resultado.Falla<CitaDto>(Fallas.Conflicto,
                    "Solo se puede reprogramar una cita confirmada.");

            var ahora = _reloj.Ahora;

            // Sección 5 de estados-cita.md: el prestador puede mover su hora dentro de las 2
            // horas y el buscador no. Es la agenda del prestador, y si le surge un imprevisto
            // impedirle moverla solo produce una inasistencia; del lado del buscador el
            // límite protege al prestador de un cambio que ya no alcanza a llenar.
            if (quien is Papel.Buscador
                && cita.BloqueHorario is { } viejo
                && viejo.AnticipacionHoras(ahora) < AnticipacionMinimaHoras)
                return Resultado.Falla<CitaDto>(Fallas.ReglaDeNegocio,
                    $"Faltan menos de {AnticipacionMinimaHoras:0} horas: ya no puedes mover esta hora. "
                    + "Puedes cancelarla explicando el motivo.");

            // CC-06: los dos bloques, bloqueados ORDENADOS POR ID. El orden global es lo que
            // hace imposible el ciclo entre dos reprogramaciones cruzadas.
            var bloques = await _repo.TomarDosBloquesAsync(cita.BloqueHorarioId, cmd.BloqueNuevoId, t);
            var nuevoBloque = bloques.FirstOrDefault(b => b.Id == cmd.BloqueNuevoId);
            var bloqueActual = bloques.FirstOrDefault(b => b.Id == cita.BloqueHorarioId);
            if (nuevoBloque is null)
                return Resultado.Falla<CitaDto>(Fallas.NoEncontrado,
                    "Esa hora ya no existe. Vuelve a cargar el calendario.");

            if (nuevoBloque.PrestadorServicioId != cita.PrestadorServicioId)
                return Resultado.Falla<CitaDto>(Fallas.Validacion,
                    "La hora nueva tiene que ser del mismo servicio.");
            if (nuevoBloque.Estado == EstadoBloque.Bloqueado)
                return Resultado.Falla<CitaDto>(Fallas.Conflicto, "El prestador bloqueó ese horario.");
            if (nuevoBloque.Estado != EstadoBloque.Libre)
                return Resultado.Falla<CitaDto>(Fallas.Conflicto,
                    "Alguien tomó esa hora recién. Elige otra, por favor.");
            if (nuevoBloque.AnticipacionHoras(ahora) < AnticipacionMinimaHoras)
                return Resultado.Falla<CitaDto>(Fallas.Validacion,
                    $"Las horas se toman con al menos {AnticipacionMinimaHoras:0} horas de anticipación.");

            var bloqueos = await _repo.BloqueosDePrestadorAsync(
                cita.PerfilPrestadorId, nuevoBloque.InicioEn, nuevoBloque.FinEn, t);
            if (bloqueos.Any(x => x.DesdeEn < nuevoBloque.FinEn && nuevoBloque.InicioEn < x.HastaEn))
                return Resultado.Falla<CitaDto>(Fallas.Conflicto, "El prestador bloqueó ese horario.");

            // T7: la vieja se cierra y su bloque vuelve a estar libre.
            var anterior = cita.Estado;
            var eraTardia = cita.EsTardia(ahora);
            cita.MarcarReprogramada();
            cita.Version++;
            bloqueActual?.Liberar();
            // JQ-3: los recordatorios de la VIEJA se apagan; la nacida tendra los suyos.
            await _avisos.AnularRecordatoriosAsync(cita.Id, t);
            _repo.AgregarCambio(new CambioCita
            {
                CitaId = cita.Id,
                Tipo = TipoCambio.Reprogramacion,
                EstadoAnterior = anterior,
                EstadoNuevo = cita.Estado,
                RealizadoPor = cmd.Autor.UsuarioId,
                Motivo = Limpiar(cmd.Motivo),
                EsTardio = eraTardia,
                OcurridoEn = ahora,
            });

            // RN-S4-05: el vínculo apunta a la PRIMERA de la cadena, nunca a la anterior. Así
            // la elegibilidad de reseña está a un salto y ningún eslabón intermedio la puede
            // romper (estados-cita.md, sección 4).
            var nacida = new Cita
            {
                Codigo = Cita.GenerarCodigo(),
                BloqueHorarioId = nuevoBloque.Id,
                BuscadorId = cita.BuscadorId,
                PrestadorServicioId = cita.PrestadorServicioId,
                PerfilPrestadorId = cita.PerfilPrestadorId,
                CitaOrigenId = cita.CitaOrigenId ?? cita.Id,
                Estado = EstadoCita.Confirmada,
                Modo = cita.Modo,
                NotaBuscador = cita.NotaBuscador,
                ClaveIdempotencia = cmd.ClaveIdempotencia,
                CreadaEn = ahora,
            };
            nuevoBloque.Reservar();
            _repo.AgregarCita(nacida);
            _repo.AgregarCambio(new CambioCita
            {
                CitaId = nacida.Id,
                Tipo = TipoCambio.Creacion,
                EstadoAnterior = null,
                EstadoNuevo = nacida.Estado,
                RealizadoPor = cmd.Autor.UsuarioId,
                OcurridoEn = ahora,
            });

            _auditor.Registrar(Auditar.Entrada(
                "reprogramar_cita", "cita", cita.Id, ahora, actorId: cmd.Autor.UsuarioId,
                contexto: new { hacia = nuevoBloque.Id, codigoNuevo = nacida.Codigo, tardio = eraTardia }));

            // A la otra parte, y ligado a la cita NACIDA: la clave es de la nueva, así que una
            // segunda reprogramación de la cadena es otro aviso y no choca con este. El perfil
            // se toma de la vieja, que llegó con él; la nueva aún no lo tiene enlazado.
            nacida.PerfilPrestador = cita.PerfilPrestador;
            if (quien is Papel.Buscador)
                AvisarAlPrestador(nacida, TipoNotificacion.CitaReprogramada,
                    "Una cita cambió de hora", $"cita-reprogramada:{nacida.Id}", ahora);
            else
                AvisarAlBuscador(nacida, TipoNotificacion.CitaReprogramada,
                    "Tu hora cambió", $"cita-reprogramada:{nacida.Id}", ahora);
            await _trabajo.GuardarAsync(t);

            nacida.BloqueHorario = nuevoBloque;
            nacida.PrestadorServicio = cita.PrestadorServicio;
            nacida.PerfilPrestador = cita.PerfilPrestador;
            return Resultado.Ok(ADto(nacida, nueva: true));
        }, ct);
    }
}
