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
    // ------------------------------------------------------------- CU-12 / CU-13: agendar

    public async Task<Resultado<CitaDto>> AgendarAsync(
        AgendarCmd cmd, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(cmd.ClaveIdempotencia))
            return Resultado.Falla<CitaDto>(Fallas.Validacion,
                "Falta la clave de idempotencia de la solicitud.");
        var nota = string.IsNullOrWhiteSpace(cmd.NotaBuscador) ? null : cmd.NotaBuscador.Trim();
        if (nota is { Length: > LargoMaximoNota })
            return Resultado.Falla<CitaDto>(Fallas.Validacion,
                $"La nota no puede superar los {LargoMaximoNota} caracteres.");

        // RN-S1-02: sin correo verificado no se agenda. Va ANTES de mirar la clave y de abrir
        // la transacción: una cuenta con un correo inventado no puede reservar bloques ni
        // mandarle avisos a ningún prestador.
        if (!await PuedeAgendarAsync(cmd.BuscadorId, ct))
            return Resultado.Falla<CitaDto>(Fallas.ReglaDeNegocio, MensajeSinVerificar);

        // Flujo 4B, antes de abrir nada: el doble envío devuelve la MISMA cita. Se vuelve a
        // comprobar dentro de la transacción, porque entre esta lectura y el INSERT cabe otra
        // solicitud con la misma clave. Solo cuenta la cita PROPIA: una clave que ya usó otra
        // persona es un conflicto, y no se le muestra nada de esa cita.
        if (await _repo.CitaPorClaveAsync(cmd.ClaveIdempotencia, cmd.BuscadorId, ct) is { } yaExiste)
            return Resultado.Ok(ADto(yaExiste, nueva: false));
        if (await _repo.ClaveDeCitaUsadaAsync(cmd.ClaveIdempotencia, ct))
            return ClaveAjena();

        return await _trabajo.EnTransaccionAsync(async t =>
        {
            // CC-01, paso 7: el bloqueo de fila. La segunda solicitud ESPERA aquí.
            var bloque = await _repo.TomarBloqueAsync(cmd.BloqueId, t);
            if (bloque is null)
                return Resultado.Falla<CitaDto>(Fallas.NoEncontrado,
                    "Esa hora ya no existe. Vuelve a cargar el calendario.");

            if (await _repo.CitaPorClaveAsync(cmd.ClaveIdempotencia, cmd.BuscadorId, t) is { } carrera)
                return Resultado.Ok(ADto(carrera, nueva: false));
            if (await _repo.ClaveDeCitaUsadaAsync(cmd.ClaveIdempotencia, t))
                return ClaveAjena();

            // Paso 8 / flujo 4A: con el bloqueo en la mano, el estado que se lee es el real.
            if (bloque.Estado == EstadoBloque.Bloqueado)
                return Resultado.Falla<CitaDto>(Fallas.Conflicto,
                    "El prestador bloqueó ese horario.");
            if (bloque.Estado != EstadoBloque.Libre)
                return Resultado.Falla<CitaDto>(Fallas.Conflicto,
                    "Alguien tomó esa hora recién. Elige otra, por favor.");

            // Paso 9: se revalida TODO en el servidor. Lo que validó el cliente no cuenta.
            var oferta = await _catalogo.DatosDePrestadorServicioAsync(bloque.PrestadorServicioId, t);
            if (!oferta.Exito || oferta.Valor is null || !oferta.Valor.Activo)
                return Resultado.Falla<CitaDto>(Fallas.Conflicto,
                    "Ese servicio ya no está disponible.");
            var o = oferta.Valor;

            if (!await _identidad.PerfilPublicadoAsync(o.PerfilPrestadorId, t))
                return Resultado.Falla<CitaDto>(Fallas.Conflicto,
                    "Ese prestador ya no está publicado.");

            // RN-S3-09: sin suscripción vigente el perfil desaparece de la búsqueda, y
            // tampoco da horas. Es la misma regla que deja la ficha de la tarjeta NFC sin
            // botón de agendar (RN-S6-10).
            if (!await _suscripciones.EstaVigenteAsync(o.PerfilPrestadorId, t))
                return Resultado.Falla<CitaDto>(Fallas.Conflicto,
                    "Ese prestador no está recibiendo horas por ahora.");

            var ahora = _reloj.Ahora;
            if (bloque.AnticipacionHoras(ahora) < AnticipacionMinimaHoras)
                return Resultado.Falla<CitaDto>(Fallas.Validacion,
                    $"Las horas se toman con al menos {AnticipacionMinimaHoras:0} horas de anticipación.");

            var bloqueos = await _repo.BloqueosDePrestadorAsync(
                o.PerfilPrestadorId, bloque.InicioEn, bloque.FinEn, t);
            if (bloqueos.Any(x => x.DesdeEn < bloque.FinEn && bloque.InicioEn < x.HastaEn))
                return Resultado.Falla<CitaDto>(Fallas.Conflicto, "El prestador bloqueó ese horario.");

            // Flujo 4E, RN-S4-06. Primero el turno de la pareja (auditoría 17-dic-2026, hallazgo
            // 6): con solo el candado del bloque, pedidos simultáneos a horas distintas contaban
            // cero todos y una cuenta se quedaba con la agenda entera. No hay riesgo de abrazo
            // mortal: cada pedido tiene UN bloque y siempre lo toma antes que este turno.
            await _repo.TomarTurnoDeParejaAsync(cmd.BuscadorId, o.PerfilPrestadorId, t);
            var activas = await _repo.CitasActivasEntreAsync(cmd.BuscadorId, o.PerfilPrestadorId, t);
            if (activas >= MaximoCitasActivasPorPrestador)
                return Resultado.Falla<CitaDto>(Fallas.Conflicto,
                    $"Ya tienes {MaximoCitasActivasPorPrestador} horas con este prestador. "
                    + "Cancela una antes de pedir otra.");

            var manual = o.ModoAgenda == nameof(ModoAgenda.Manual);
            var cita = new Cita
            {
                Codigo = Cita.GenerarCodigo(),
                BloqueHorarioId = bloque.Id,
                BuscadorId = cmd.BuscadorId,
                PrestadorServicioId = bloque.PrestadorServicioId,
                PerfilPrestadorId = o.PerfilPrestadorId,
                Estado = manual ? EstadoCita.Solicitada : EstadoCita.Confirmada,
                Modo = manual ? ModoAgenda.Manual : ModoAgenda.Automatico,
                NotaBuscador = nota,
                ExpiraEn = manual ? ahora + PlazoDeRespuestaManual : null,
                ClaveIdempotencia = cmd.ClaveIdempotencia,
                CreadaEn = ahora,
            };

            // Paso 10: la cita nace y el bloque pasa a reservado, en la misma transacción.
            bloque.Reservar();
            _repo.AgregarCita(cita);
            _repo.AgregarCambio(new CambioCita
            {
                CitaId = cita.Id,
                Tipo = TipoCambio.Creacion,
                EstadoAnterior = null,
                EstadoNuevo = cita.Estado,
                RealizadoPor = cmd.BuscadorId,
                OcurridoEn = ahora,
            });

            // Paso 11: el contacto que habilitará la reseña (S5). Va DENTRO de la
            // transacción porque es la única puerta a la elegibilidad: crearlo después y
            // fallar la perdería sin que nadie se enterara.
            _contactos.Registrar(new Contacto
            {
                BuscadorId = cmd.BuscadorId,
                PerfilPrestadorId = o.PerfilPrestadorId,
                CitaId = cita.Id,
                Origen = OrigenContacto.Cita,
                Canal = CanalContacto.Formulario,
                OcurridoEn = ahora,
            });

            _auditor.Registrar(Auditar.Entrada(
                manual ? "solicitar_cita" : "agendar_cita", "cita", cita.Id, ahora,
                actorId: cmd.BuscadorId,
                contexto: new { cita.Codigo, bloque = bloque.Id, modo = cita.Modo.ToString() }));

            // Paso 12: confirmar. R-1, el único parcial sobre el bloque, es la última
            // garantía: si alguien agregara mañana un camino sin FOR UPDATE, la base lo para.
            await _trabajo.GuardarAsync(t);

            // JQ-1: los avisos, en la MISMA transacción, después de que R-1 aceptó la cita. Se
            // relee la cita porque el usuario del prestador cuelga de su perfil, y MOD-01 no
            // lo expone: la relectura es la de siempre (CitaParaCambioAsync, con el perfil).
            var conPerfil = await _repo.CitaParaCambioAsync(cita.Id, t) ?? cita;
            if (manual)
            {
                AvisarAlPrestador(conPerfil, TipoNotificacion.CitaSolicitada,
                    "Tienes una solicitud de hora", $"cita-solicitada:{cita.Id}", ahora);
            }
            else
            {
                // Modo automático: nadie tiene que responder, así que se enteran los dos.
                AvisarAlPrestador(conPerfil, TipoNotificacion.CitaConfirmada,
                    "Tienes una hora nueva", ClaveConfirmada(cita, AvisosDeCita.RolPrestador), ahora);
                AvisarAlBuscador(cita, TipoNotificacion.CitaConfirmada,
                    "Tu hora quedó confirmada", ClaveConfirmada(cita, AvisosDeCita.RolBuscador), ahora);
            }
            await _trabajo.GuardarAsync(t);

            cita.BloqueHorario = bloque;
            return Resultado.Ok(ADto(cita, nueva: true, servicio: o.Nombre));
        }, ct);
    }

    public async Task<IReadOnlyList<CitaDto>> MisCitasAsync(
        Guid usuarioId, Guid? perfilPrestadorId, CancellationToken ct = default)
    {
        var mias = await _repo.CitasDeBuscadorAsync(usuarioId, ct);
        var recibidas = perfilPrestadorId is null
            ? Array.Empty<Cita>()
            : await _repo.CitasDePrestadorAsync(perfilPrestadorId.Value, ct);

        return mias.Concat(recibidas)
            .DistinctBy(c => c.Id)
            .OrderBy(c => c.BloqueHorario?.InicioEn ?? c.CreadaEn)
            .Select(c => ADto(c, nueva: false))
            .ToList();
    }
}
