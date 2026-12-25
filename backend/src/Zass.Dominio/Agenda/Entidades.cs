using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;

namespace Zass.Dominio.Agenda;

/// <summary>CL-14 · TBL-16. La regla recurrente de atencion.</summary>
public class Disponibilidad
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PerfilPrestadorId { get; set; }
    public Guid PrestadorServicioId { get; set; }
    /// <summary>1 lunes a 7 domingo.</summary>
    public short DiaSemana { get; set; }
    public TimeOnly HoraInicio { get; set; }
    public TimeOnly HoraFin { get; set; }
    public short DuracionBloqueMin { get; set; } = 30;
    public DateOnly VigenteDesde { get; set; }
    public DateOnly? VigenteHasta { get; set; }
    public bool Activa { get; set; } = true;

    public PerfilPrestador? PerfilPrestador { get; set; }
    public PrestadorServicio? PrestadorServicio { get; set; }

    public bool Solapa(Disponibilidad otra) =>
        PrestadorServicioId == otra.PrestadorServicioId
        && DiaSemana == otra.DiaSemana
        && HoraInicio < otra.HoraFin && otra.HoraInicio < HoraFin;

    /// <summary>
    /// Genera las instancias concretas. La disponibilidad es la regla; el bloque, la
    /// instancia. Cambiar la regla no destruye las citas ya confirmadas (RN-S4-09).
    ///
    /// <para>
    /// Los dias y las horas de aqui son CHILENOS, no UTC: «lunes de 09:00 a 11:00» es el
    /// reloj de la pared del prestador. La conversion la hace <see cref="HoraDeChile"/>, y
    /// la columna guarda UTC como todo lo demas. Antes se tomaban como UTC y la agenda salia
    /// corrida tres o cuatro horas, segun el horario de verano.
    /// </para>
    /// </summary>
    public List<BloqueHorario> GenerarBloques(DateOnly desde, DateOnly hasta)
    {
        var bloques = new List<BloqueHorario>();
        if (!Activa) return bloques;

        for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
        {
            if ((short)(((int)dia.DayOfWeek + 6) % 7 + 1) != DiaSemana) continue;
            if (dia < VigenteDesde) continue;
            if (VigenteHasta is not null && dia > VigenteHasta) continue;

            var cursor = HoraInicio;
            while (cursor.AddMinutes(DuracionBloqueMin) <= HoraFin)
            {
                // Null el dia que entra el horario de verano: esa hora de pared no ocurre, y
                // un bloque que no llega nunca no se puede reservar.
                var inicio = HoraDeChile.AUtc(dia, cursor);
                if (inicio is not null)
                    bloques.Add(new BloqueHorario
                    {
                        DisponibilidadId = Id,
                        PerfilPrestadorId = PerfilPrestadorId,
                        PrestadorServicioId = PrestadorServicioId,
                        InicioEn = inicio.Value,
                        FinEn = inicio.Value.AddMinutes(DuracionBloqueMin),
                        Estado = EstadoBloque.Libre
                    });
                cursor = cursor.AddMinutes(DuracionBloqueMin);
            }
        }
        return bloques;
    }
}

/// <summary>CL-15 · TBL-17. Una franja concreta y reservable.</summary>
public class BloqueHorario
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid DisponibilidadId { get; set; }
    public Guid PerfilPrestadorId { get; set; }
    public Guid PrestadorServicioId { get; set; }
    public DateTime InicioEn { get; set; }
    public DateTime FinEn { get; set; }
    public EstadoBloque Estado { get; set; } = EstadoBloque.Libre;

    public PerfilPrestador? PerfilPrestador { get; set; }
    public PrestadorServicio? PrestadorServicio { get; set; }
    public Cita? Cita { get; set; }

    public double AnticipacionHoras(DateTime ahora) => (InicioEn - ahora).TotalHours;
    public bool EstaDisponible(DateTime ahora) =>
        Estado == EstadoBloque.Libre && AnticipacionHoras(ahora) >= 2;

    public void Reservar() => Estado = EstadoBloque.Reservado;
    public void Liberar() => Estado = EstadoBloque.Libre;
    public void Bloquear() => Estado = EstadoBloque.Bloqueado;
    public void Vencer() => Estado = EstadoBloque.Vencido;
}

/// <summary>TBL-20. No modifica los bloques: se cruza al consultar.</summary>
public class BloqueoAgenda
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PerfilPrestadorId { get; set; }
    public DateTime DesdeEn { get; set; }
    public DateTime HastaEn { get; set; }
    public string? Motivo { get; set; }
}

/// <summary>CL-16 · TBL-18. El compromiso entre dos personas.</summary>
public class Cita
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Codigo { get; set; } = "";
    public Guid BloqueHorarioId { get; set; }
    public Guid BuscadorId { get; set; }
    public Guid PrestadorServicioId { get; set; }
    public Guid PerfilPrestadorId { get; set; }
    /// <summary>La PRIMERA de la cadena de reprogramaciones, no la anterior (RN-S4-05).</summary>
    public Guid? CitaOrigenId { get; set; }
    public EstadoCita Estado { get; set; } = EstadoCita.Solicitada;
    /// <summary>
    /// T10: «Indica quien falto». Solo tiene sentido junto a <see cref="EstadoCita.NoAsistio"/>;
    /// en cualquier otro estado vale <see cref="FaltaEnCita.Nadie"/>. No se asigna desde fuera
    /// del dominio: lo mueve <see cref="AcusarInasistencia"/>, que es quien conoce la regla.
    /// </summary>
    public FaltaEnCita QuienFalto { get; set; } = FaltaEnCita.Nadie;
    public ModoAgenda Modo { get; set; }
    public string? NotaBuscador { get; set; }
    public DateTime? ExpiraEn { get; set; }
    public string? ClaveIdempotencia { get; set; }
    public int Version { get; set; }
    public DateTime CreadaEn { get; set; } = DateTime.UtcNow;

    public BloqueHorario? BloqueHorario { get; set; }
    public Usuario? Buscador { get; set; }
    public PrestadorServicio? PrestadorServicio { get; set; }
    public PerfilPrestador? PerfilPrestador { get; set; }
    public List<CambioCita> Cambios { get; set; } = new();

    public static string GenerarCodigo()
    {
        const string alfabeto = "ABCDEFGHJKMNPQRSTUVWXYZ23456789";
        var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(4);
        return "ZS-" + new string(bytes.Select(b => alfabeto[b % alfabeto.Length]).ToArray());
    }

    public bool EstaActiva() =>
        Estado is EstadoCita.Solicitada or EstadoCita.Confirmada;

    /// <summary>RN-S4-04: menos de 12 h de anticipacion es cancelacion tardia.</summary>
    public bool EsTardia(DateTime ahora) =>
        BloqueHorario is not null && (BloqueHorario.InicioEn - ahora).TotalHours < 12;

    public Resultado Confirmar()
    {
        if (Estado != EstadoCita.Solicitada)
            return Resultado.Falla(Fallas.Conflicto, "Esta cita ya no está pendiente.");
        Estado = EstadoCita.Confirmada;
        ExpiraEn = null;
        return Resultado.Ok();
    }

    public Resultado Rechazar()
    {
        if (Estado != EstadoCita.Solicitada)
            return Resultado.Falla(Fallas.Conflicto, "Esta cita ya no está pendiente.");
        Estado = EstadoCita.Rechazada;
        return Resultado.Ok();
    }

    public Resultado Cancelar()
    {
        if (!EstaActiva())
            return Resultado.Falla(Fallas.Conflicto, "Esta cita ya no se puede cancelar.");
        Estado = EstadoCita.Cancelada;
        return Resultado.Ok();
    }

    public void MarcarReprogramada() => Estado = EstadoCita.Reprogramada;

    /// <summary>
    /// T8. Pasó la hora de la cita. Es lo que abre la puerta de CS-12: sin este paso nadie
    /// podría marcar asistencia, y se podría marcar «realizada» una cita futura y reseñar sin
    /// que el servicio hubiera ocurrido.
    /// </summary>
    public Resultado PasarAPendienteAsistencia()
    {
        if (Estado != EstadoCita.Confirmada)
            return Resultado.Falla(Fallas.Conflicto, "Solo una cita confirmada pasa a esperar asistencia.");
        Estado = EstadoCita.PendienteAsistencia;
        return Resultado.Ok();
    }

    /// <summary>
    /// T11. Pasaron 72 h sin que el prestador marcara nada. Se asume realizada: lo contrario
    /// dejaría al buscador sin poder reseñar por una omisión que no es suya.
    /// </summary>
    public Resultado AsumirRealizada()
    {
        if (Estado != EstadoCita.PendienteAsistencia)
            return Resultado.Falla(Fallas.Conflicto, "Solo se asume realizada una cita que esperaba asistencia.");
        Estado = EstadoCita.Realizada;
        return Resultado.Ok();
    }

    /// <summary>
    /// T9. El prestador confirma que la cita ocurrió. Solo desde `pendiente_asistencia`: una vez
    /// que alguien dijo «no vino», esto ya no la devuelve a realizada. Quien se sienta acusado
    /// injustamente responde acusando (lo que produce <see cref="FaltaEnCita.Discrepancia"/>),
    /// que es el camino que dejó la decisión del 11-nov-2026; no hay un «yo sí fui» unilateral.
    /// </summary>
    public Resultado RegistrarAsistencia()
    {
        if (Estado != EstadoCita.PendienteAsistencia)
            return Resultado.Falla(Fallas.Conflicto,
                "Solo se registra asistencia después de la hora de la cita.");
        Estado = EstadoCita.Realizada;
        return Resultado.Ok();
    }

    /// <summary>
    /// T10, en su forma completa (decisión de Pablo, 11-nov-2026). Una parte acusa a la OTRA de
    /// no haber ido. <paramref name="aQuien"/> es el ausente, nunca quien habla: acusarse a uno
    /// mismo no es un caso que haya que rechazar, es un caso que no se puede expresar, porque
    /// quien llama no elige el valor —lo deduce de su papel en la cita.
    ///
    /// Es idempotente y acumulativo: repetir la misma acusación no cambia nada, y la contraria
    /// lleva a <see cref="FaltaEnCita.Discrepancia"/>, de donde ya no se sale. Por eso acepta
    /// también una cita que ya está en `no_asistio`: si exigiera `pendiente_asistencia`, el
    /// primero en hablar dejaría al otro sin poder responder y la discrepancia sería imposible.
    /// </summary>
    public Resultado AcusarInasistencia(FaltaEnCita aQuien)
    {
        if (aQuien is not (FaltaEnCita.Cliente or FaltaEnCita.Prestador))
            return Resultado.Falla(Fallas.Validacion, "Hay que decir quién faltó.");

        if (Estado is not (EstadoCita.PendienteAsistencia or EstadoCita.NoAsistio))
            return Resultado.Falla(Fallas.Conflicto,
                "Solo se marca inasistencia después de la hora de la cita.");

        Estado = EstadoCita.NoAsistio;
        QuienFalto = QuienFalto switch
        {
            FaltaEnCita.Nadie => aQuien,
            var ya when ya == aQuien => ya,          // repetirlo no agrega nada
            _ => FaltaEnCita.Discrepancia,           // cada uno acusa al otro
        };
        return Resultado.Ok();
    }

    /// <summary>
    /// Plazo para que el buscador reporte que el prestador no llegó, después de que la cita
    /// pasó a `realizada` (spec 2026-12-23, 3.1). Cuenta desde la hora de fin.
    /// </summary>
    public static readonly TimeSpan VentanaParaAcusar = TimeSpan.FromDays(7);

    /// <summary>
    /// Ventana de acusación posterior (spec 3.1). Solo el buscador puede acusar al prestador
    /// desde `realizada`, y solo si nadie había registrado falta. Pasa la cita a `no_asistio`.
    /// Repetirla dentro de la ventana no cambia nada. El prestador no puede acusar desde aquí.
    /// </summary>
    public Resultado AcusarInasistenciaTardia(FaltaEnCita aQuien, DateTime ahora, DateTime finEn)
    {
        if (aQuien != FaltaEnCita.Prestador)
            return Resultado.Falla(Fallas.Conflicto,
                "Desde una cita realizada solo se puede reportar que el prestador no llegó.");

        if (Estado == EstadoCita.NoAsistio && QuienFalto == FaltaEnCita.Prestador)
            return Resultado.Ok();                     // idempotente

        if (Estado != EstadoCita.Realizada || QuienFalto != FaltaEnCita.Nadie)
            return Resultado.Falla(Fallas.Conflicto, "Esta cita ya no admite esa acusación.");

        if (ServicioConfirmado)
            return Resultado.Falla(Fallas.Conflicto, "Ya confirmaste que el servicio se hizo.");

        if (ahora > finEn + VentanaParaAcusar)
            return Resultado.Falla(Fallas.Conflicto, "Ya pasó el plazo para reportar la inasistencia.");

        Estado = EstadoCita.NoAsistio;
        QuienFalto = FaltaEnCita.Prestador;
        return Resultado.Ok();
    }

    /// <summary>Plazo del prestador para responder desde que se le avisa del reporte (24-dic-2026).</summary>
    public static readonly TimeSpan PlazoParaResponder = TimeSpan.FromDays(7);

    /// <summary>
    /// El buscador dijo que el servicio se hizo. Vive en el historial (TBL-19) y no en una
    /// columna: exige tener <see cref="Cambios"/> cargado.
    /// </summary>
    public bool ServicioConfirmado => Cambios.Any(c => c.Tipo == TipoCambio.ServicioConfirmado);

    /// <summary>
    /// Cuándo pasó a `no_asistio`, que es cuando se avisó. Es la PRIMERA vez: repetir el reporte
    /// no le regala más plazo a nadie. Null si el historial no lo dice.
    /// </summary>
    public DateTime? AcusadaEn => Cambios
        .Where(c => c.EstadoNuevo == EstadoCita.NoAsistio && c.EstadoAnterior != EstadoCita.NoAsistio)
        .Min(c => (DateTime?)c.OcurridoEn);

    /// <summary>
    /// El buscador confirma que el servicio se hizo. Solo desde `realizada`: a ese estado se
    /// llega porque el prestador lo marcó o porque pasaron 72 h, así que agendar y confirmarse
    /// solo no fabrica una reseña (CU-16).
    /// </summary>
    public Resultado ConfirmarServicio() => Estado == EstadoCita.Realizada
        ? Resultado.Ok()
        : Resultado.Falla(Fallas.Conflicto, "Solo se confirma el servicio de una cita realizada.");

    /// <summary>
    /// El prestador reportado responde «sí fui»: las versiones se contradicen y la cita queda en
    /// <see cref="FaltaEnCita.Discrepancia"/>. Con plazo, para que no pueda bloquear una reseña
    /// meses después.
    /// </summary>
    public Resultado ResponderFalta(DateTime ahora)
    {
        if (Estado != EstadoCita.NoAsistio || QuienFalto is not (FaltaEnCita.Prestador or FaltaEnCita.Discrepancia))
            return Resultado.Falla(Fallas.Conflicto, "No hay un reporte que responder en esta cita.");

        if (QuienFalto == FaltaEnCita.Discrepancia) return Resultado.Ok();      // idempotente

        if (AcusadaEn is { } desde && ahora > desde + PlazoParaResponder)
            return Resultado.Falla(Fallas.Conflicto, "Ya pasó el plazo de 7 días para responder.");

        QuienFalto = FaltaEnCita.Discrepancia;
        return Resultado.Ok();
    }

    // Aquí vivía `HabilitaResena()`. Se borró: quién puede reseñar lo decide UNA sola pieza,
    // `ReglasDeResenas.EvaluarContacto`, que es la que de verdad corre. Había tres copias de
    // esta respuesta y ya se contradecían entre sí; con `QuienFalto` encima, la que ganara
    // habría dependido de cuál conectara el siguiente que pasara por aquí.
}

/// <summary>CL-17 · TBL-19. Historial inmutable: solo se inserta, nunca se edita.</summary>
public class CambioCita
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid CitaId { get; set; }
    public TipoCambio Tipo { get; set; }
    public EstadoCita? EstadoAnterior { get; set; }
    public EstadoCita EstadoNuevo { get; set; }
    public Guid? RealizadoPor { get; set; }
    public string? Motivo { get; set; }
    public bool EsTardio { get; set; }
    public DateTime OcurridoEn { get; set; } = DateTime.UtcNow;
}
