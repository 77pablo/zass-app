using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>
/// MOD-06. Lo que la agenda necesita de la base: TBL-16 a TBL-20.
///
/// Es el puerto más grande del sistema, y eso es consecuencia del diseño, no un descuido:
/// «toda la complejidad de CC-01, CC-02, CC-04 y CC-06 vive adentro y no se filtra a la
/// interfaz» (tabla-de-modulos.md, MOD-06). Los tres métodos que bloquean filas están aquí
/// porque solo PostgreSQL puede darlos; el resto de la regla vive en la capa de aplicación.
/// </summary>
public interface IRepositorioAgenda
{
    // ------------------------------------------------------- TBL-16 disponibilidad (CU-11)

    Task<IReadOnlyList<Disponibilidad>> DisponibilidadesDeServicioAsync(
        Guid prestadorServicioId, CancellationToken ct = default);

    Task<IReadOnlyList<Disponibilidad>> DisponibilidadesDePrestadorAsync(
        Guid perfilPrestadorId, CancellationToken ct = default);

    void AgregarDisponibilidad(Disponibilidad disponibilidad);

    // ------------------------------------------------------- TBL-17 bloque_horario

    /// <summary>Los bloques de un servicio en una ventana, para pintar el calendario (API-35).</summary>
    Task<IReadOnlyList<BloqueHorario>> BloquesDeServicioAsync(
        Guid prestadorServicioId, DateTime desde, DateTime hasta, CancellationToken ct = default);

    /// <summary>
    /// Los inicios que YA existen en la ventana. Generar bloques es idempotente gracias a
    /// esto: el Planificador extiende la ventana cada noche y no debe duplicar lo de ayer.
    /// </summary>
    Task<IReadOnlyCollection<DateTime>> IniciosYaGeneradosAsync(
        Guid prestadorServicioId, DateTime desde, DateTime hasta, CancellationToken ct = default);

    void AgregarBloques(IEnumerable<BloqueHorario> bloques);

    /// <summary>
    /// Quita los bloques futuros que esa regla generó y que **nadie reservó**. Es RN-S4-09:
    /// cambiar la disponibilidad no toca las citas ya confirmadas. Devuelve cuántos quitó.
    /// </summary>
    Task<int> QuitarBloquesLibresDeAsync(
        Guid disponibilidadId, DateTime desde, CancellationToken ct = default);

    // ------------------------------------------------------- TBL-20 bloqueo_agenda (CS-11)

    Task<IReadOnlyList<BloqueoAgenda>> BloqueosDePrestadorAsync(
        Guid perfilPrestadorId, DateTime desde, DateTime hasta, CancellationToken ct = default);

    void AgregarBloqueo(BloqueoAgenda bloqueo);

    /// <summary>Los bloqueos que aún no terminaron. Los pasados no sirven para nada en pantalla.</summary>
    Task<IReadOnlyList<BloqueoAgenda>> BloqueosVigentesDeAsync(
        Guid perfilPrestadorId, DateTime ahora, CancellationToken ct = default);

    /// <summary>
    /// Rastreado, y con el dueño dentro de la consulta: un bloqueo ajeno no se distingue de
    /// uno que no existe.
    /// </summary>
    Task<BloqueoAgenda?> BloqueoDeAsync(
        Guid perfilPrestadorId, Guid bloqueoId, CancellationToken ct = default);

    void QuitarBloqueo(BloqueoAgenda bloqueo);

    // ------------------------------------------------------- CC-01: el bloqueo de fila

    /// <summary>
    /// <c>SELECT ... FOR UPDATE</c> sobre la fila del bloque. La segunda transacción que
    /// llega **espera** aquí; cuando el bloqueo se libera lee el estado ya actualizado y se
    /// retira limpiamente con un 409 (CC-01).
    ///
    /// Solo tiene sentido dentro de <see cref="IUnidadDeTrabajo.EnTransaccionAsync{T}"/>:
    /// fuera de una transacción el bloqueo se suelta al terminar la consulta y no protege nada.
    /// </summary>
    Task<BloqueHorario?> TomarBloqueAsync(Guid bloqueId, CancellationToken ct = default);

    /// <summary>Si existe cita activa sobre ese bloque. La última palabra la tiene R-1.</summary>
    Task<bool> TieneCitaActivaAsync(Guid bloqueId, CancellationToken ct = default);

    // ------------------------------------------------------- TBL-18 cita, TBL-19 cambio_cita

    Task<Cita?> CitaPorIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// La cita que creó esta clave, si ya existe Y es de ese buscador (CC-04, flujo 4B de
    /// CU-12). Devolverla es lo que convierte un doble envío en la misma respuesta en vez de
    /// una segunda cita.
    ///
    /// Filtra por dueño a propósito: la clave la inventa el cliente, así que buscarla en toda
    /// la tabla le entregaría la cita AJENA (nota, código, prestador) a quien presentara una
    /// clave que ya usó otra persona. Que exista pero sea de otro lo dice
    /// <see cref="ClaveDeCitaUsadaAsync"/>, sin devolver nada de esa cita.
    /// </summary>
    Task<Cita?> CitaPorClaveAsync(
        string claveIdempotencia, Guid buscadorId, CancellationToken ct = default);

    /// <summary>
    /// Si alguna cita, de quien sea, ya usa esa clave. Solo un sí o un no: sirve para responder
    /// un conflicto controlado antes de que el índice único lo convierta en un 500.
    /// </summary>
    Task<bool> ClaveDeCitaUsadaAsync(string claveIdempotencia, CancellationToken ct = default);

    /// <summary>
    /// RN-S4-06 bajo concurrencia (auditoría 17-dic-2026, hallazgo 6): pone en fila, hasta que
    /// termine la transacción, a los pedidos de ESTE buscador a ESTE prestador. El candado del
    /// bloque no alcanza: pedidos simultáneos a horas distintas toman candados distintos y todos
    /// contarían cero. Se llama dentro de la transacción y justo antes de
    /// <see cref="CitasActivasEntreAsync"/>. A otras parejas no las frena.
    /// </summary>
    Task TomarTurnoDeParejaAsync(
        Guid buscadorId, Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>Cuántas activas tiene ese buscador con ese prestador (RN-S4-06, tope de 3).</summary>
    Task<int> CitasActivasEntreAsync(
        Guid buscadorId, Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>
    /// La consulta de elegibilidad que usa MOD-11 (sección 4.1). Un `bool`: reseñas no sabe
    /// que existe una tabla `cita` ni cuántos estados tiene.
    /// </summary>
    Task<bool> HuboCitaRealizadaAsync(
        Guid buscadorId, Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>
    /// La cola interna de revision (decision de Pablo, 11-nov-2026): las citas en las que cada
    /// parte acusa a la otra de no haber ido. Sin tabla aparte y sin aviso a nadie, porque
    /// MOD-06 no emite notificaciones: la cola ES esta consulta.
    /// </summary>
    Task<IReadOnlyList<Cita>> CitasEnDisputaAsync(int maximo, CancellationToken ct = default);

    /// <summary>Las citas de alguien, de los dos lados. Con el bloque y el servicio incluidos.</summary>
    Task<IReadOnlyList<Cita>> CitasDeBuscadorAsync(
        Guid buscadorId, CancellationToken ct = default);

    Task<IReadOnlyList<Cita>> CitasDePrestadorAsync(
        Guid perfilPrestadorId, CancellationToken ct = default);

    // ------------------------------------------------------- lo que dispara el tiempo (A-09)

    /// <summary>T5. Solicitadas cuyo plazo de 24 h ya venció. Solo los ids: cada una se procesa en su transacción.</summary>
    Task<IReadOnlyList<Guid>> CitasPorExpirarAsync(DateTime ahora, int maximo, CancellationToken ct = default);

    /// <summary>T8. Confirmadas cuya hora ya terminó.</summary>
    Task<IReadOnlyList<Guid>> CitasTerminadasAsync(DateTime ahora, int maximo, CancellationToken ct = default);

    /// <summary>T11. Pendientes de asistencia cuya hora terminó antes de <paramref name="limite"/>.</summary>
    Task<IReadOnlyList<Guid>> CitasSinAsistenciaAsync(DateTime limite, int maximo, CancellationToken ct = default);

    /// <summary>
    /// JQ-3. Confirmadas en la ventana de algun recordatorio, agendadas con la anticipacion que
    /// ese recordatorio pide y que aun no lo tienen. Solo los ids.
    /// </summary>
    Task<IReadOnlyList<Guid>> CitasPorRecordarAsync(DateTime ahora, int maximo, CancellationToken ct = default);

    /// <summary>
    /// La cita RASTREADA, con su bloque, para poder cambiarle el estado. Separada de
    /// <see cref="CitaPorIdAsync"/> porque esa es de lectura y puede venir sin rastreo.
    /// </summary>
    Task<Cita?> CitaParaCambioAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Para reenviar recordatorio: con FOR UPDATE (patrón CC-01), igual que TomarBloqueAsync.
    /// </summary>
    Task<Cita?> CitaParaReenviarAsync(Guid id, CancellationToken ct = default);

    // ------------------------------------------------------- CS-13: reenviar recordatorio

    /// <summary>
    /// Cuenta cuántos reenvios de recordatorio se han hecho hoy para una cita.
    /// Busca por prefijo de clave idempotencia: "recordatorio-reenviado:<citaId>:<rol>:<fechaChile>:<n>".
    /// </summary>
    Task<int> ContarReenviosRecordatorioAsync(
        Guid citaId, string prefijoHoy, CancellationToken ct = default);

    // ------------------------------------------------------- CC-06: el abrazo mortal

    /// <summary>
    /// Los dos bloques de una reprogramación, bloqueados **ordenados por id**. Con un orden
    /// global el ciclo no puede formarse: dos reprogramaciones cruzadas piden X antes que Y
    /// las dos, una espera a la otra y las dos terminan (CC-06).
    ///
    /// Devuelve los que existan, de uno o de dos en dos: quien llama comprueba cuáles faltan.
    /// </summary>
    Task<IReadOnlyList<BloqueHorario>> TomarDosBloquesAsync(
        Guid unoId, Guid otroId, CancellationToken ct = default);

    /// <summary>
    /// <c>SET LOCAL lock_timeout</c>. CC-06 lo pide: si algo imprevisto hace esperar más de
    /// unos segundos, mejor fallar rápido con un mensaje claro que dejar a alguien mirando
    /// una pantalla que no responde. `LOCAL` significa «solo en esta transacción».
    /// </summary>
    Task FijarEsperaDeBloqueoAsync(TimeSpan limite, CancellationToken ct = default);

    void AgregarCita(Cita cita);
    void AgregarCambio(CambioCita cambio);
}
