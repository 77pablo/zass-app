namespace Zass.Infraestructura.Fondo;

/// <summary>
/// Sección <c>Zass:Fondo</c>. El planificador A-09: cada cuánto mira si le toca correr algo.
/// </summary>
public sealed class OpcionesFondo
{
    public const string Seccion = "Zass:Fondo";

    /// <summary>
    /// Apagarlo deja los trabajos sin correr, sin romper nada más. Lo apagan las pruebas de
    /// la API, que levantan el servidor entero: un trabajo que vence suscripciones en medio
    /// de otra prueba la pondría roja sin que nadie entienda por qué.
    /// </summary>
    public bool Activo { get; set; } = true;

    /// <summary>
    /// Cada cuánto se pregunta a la base si algún trabajo está vencido. No es cada cuánto
    /// corre el trabajo: eso lo decide <c>proxima_corrida_en</c> en la fila, que es lo único
    /// que comparten las réplicas.
    /// </summary>
    public int SondeoSegundos { get; set; } = 300;

    /// <summary>
    /// Cada cuánto despiertan a la base el planificador, el correo y el push cuando NADIE usa la
    /// API (ver <see cref="CicloDeFondo"/>). Tiene que superar de sobra los 5 minutos que Neon
    /// espera antes de suspender. Con 0 no hay reposo: vuelven los sondeos fijos de antes.
    /// Con 30 minutos, sin uso una tarea corre a lo más media hora tarde; los recordatorios de cita
    /// lo aguantan (el de 2 h puede salir hasta 30 min antes).
    /// </summary>
    public int ReposoSegundos { get; set; } = 1800;

    internal TimeSpan Reposo => TimeSpan.FromSeconds(Math.Max(0, ReposoSegundos));

    /// <summary>Cada cuánto corre el trabajo diario de suscripciones.</summary>
    public int IntervaloHoras { get; set; } = 24;

    /// <summary>
    /// Cada cuánto se revisan las citas (T5, T8, T11). estados-cita.md pide 15 minutos para T8: es lo
    /// que tarda un prestador en poder marcar asistencia después de la hora.
    /// </summary>
    public int CitasCadaMinutos { get; set; } = 15;

    /// <summary>
    /// Cada cuánto se purgan las cuentas que no verificaron el correo en 72 h (auditoría
    /// 22-nov-2026). Cada hora: una cuenta queda retenida a lo más 73 h, no 96.
    /// </summary>
    public int CuentasSinVerificarCadaMinutos { get; set; } = 60;

    /// <summary>
    /// Cada cuánto se concilian los cobros automáticos Pendientes con la pasarela (25-nov-2026).
    /// Cada hora: con la espera de 30 min, uno que se puede resolver queda resuelto antes de las
    /// 3 h que mira «Vigilar planificador».
    /// </summary>
    public int ConciliarCobrosCadaMinutos { get; set; } = 60;

    /// <summary>
    /// Cuánto se reserva el trabajo quien lo toma. Tiene que superar de sobra lo que tarda:
    /// si vence a mitad, otra réplica lo retomaría en paralelo. Vencer y avisar son dos
    /// consultas y unos cuantos INSERT, así que diez minutos es holgado.
    /// </summary>
    public int ReservaMinutos { get; set; } = 10;

    /// <summary>
    /// Espera antes de volver a intentar un trabajo que se cayó. Corto a propósito: si falló
    /// por algo pasajero conviene reintentar hoy, no mañana.
    /// </summary>
    public int EsperaTrasFalloMinutos { get; set; } = 30;

    /// <summary>Cada cuántas horas corre el barrido de archivos huérfanos (auditoría 22-nov-2026).</summary>
    public int BarridoDeArchivosCadaHoras { get; set; } = 24;

    /// <summary>
    /// Cuánto tiene que tener un archivo sin fila para contarse como huérfano. Cubre la ventana de
    /// una subida a medio camino entre guardar el archivo y escribir la fila: nunca menos de una hora.
    /// </summary>
    public int BarridoDeArchivosMargenHoras { get; set; } = 24;

    /// <summary>Lo máximo que una corrida intenta borrar. Si lo alcanza, lo registra y corta.</summary>
    public int BarridoDeArchivosTopePorCorrida { get; set; } = 500;
}
