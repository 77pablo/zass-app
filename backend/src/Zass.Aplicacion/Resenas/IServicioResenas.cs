using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;

namespace Zass.Aplicacion.Resenas;

/// <summary>
/// MOD-11 · S5. Elegibilidad, reseñas, respuestas, reportes y reputación (CU-16, CU-17, CU-18,
/// CS-15, CS-16 y CS-17).
///
/// Recibe ids de USUARIO (quién eres lo decide la sesión) y busca por su cuenta el perfil que
/// necesita: así quien llama no compone nada y el dueño de una reseña se decide en un solo sitio.
/// </summary>
public interface IServicioResenas
{
    /// <summary>API-46. Deja constancia de un contacto desde la ficha: arranca el reloj de los 7 días.</summary>
    Task<Resultado<Guid>> RegistrarContactoAsync(
        Guid buscadorId, Guid perfilPrestadorId, OrigenContacto origen, CanalContacto canal,
        Guid? citaId = null, CancellationToken ct = default);

    /// <summary>API-47. Si puede reseñar a ese prestador y, si no, qué falta y desde cuándo.</summary>
    Task<Resultado<ResultadoElegibilidad>> EsElegibleAsync(
        Guid buscadorId, Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>API-48. Publica. Revalida la elegibilidad en el servidor, dentro de la transacción.</summary>
    Task<Resultado<ResultadoPublicacion>> PublicarAsync(
        PublicarResenaCmd cmd, CancellationToken ct = default);

    /// <summary>API-49 · CS-16. Edita dentro de las 72 h; guarda la versión anterior en auditoría.</summary>
    Task<Resultado<ResultadoPublicacion>> EditarAsync(
        EditarResenaCmd cmd, CancellationToken ct = default);

    /// <summary>
    /// API-50. Crea la respuesta del prestador, o la reemplaza si ya había una (RN-S5-06: una por
    /// reseña, editable siempre). Devuelve true si la creó, false si la editó.
    /// </summary>
    Task<Resultado<bool>> ResponderAsync(
        Guid resenaId, Guid prestadorUsuarioId, string texto, CancellationToken ct = default);

    /// <summary>API-51. Reporta con motivo tipificado; un motivo grave oculta la reseña en el acto.</summary>
    Task<Resultado> ReportarAsync(
        Guid resenaId, Guid autorId, MotivoReporte motivo, string? detalle,
        CancellationToken ct = default);

    /// <summary>API-52. La cola del moderador, sin los reclamos en que él es parte.</summary>
    Task<Resultado<IReadOnlyList<FilaDeCola>>> ColaDeReportesAsync(
        Guid moderadorId, CancellationToken ct = default);

    /// <summary>API-53. Mantiene o retira la reseña, con el motivo escrito.</summary>
    Task<Resultado> ResolverReporteAsync(
        Guid reporteId, Guid moderadorId, bool retirar, string motivo,
        CancellationToken ct = default);

    /// <summary>
    /// API-65. Las reseñas que escribí, de la más nueva a la más vieja. Sin esto, la ventana de
    /// edición de 72 h (CS-16) solo existiría en la pantalla donde se acaba de publicar: quien
    /// volviera al día siguiente no tendría forma de llegar a su propia reseña.
    /// </summary>
    Task<Resultado<IReadOnlyList<MiResenaDto>>> MisResenasAsync(
        Guid autorId, CancellationToken ct = default);

    /// <summary>MOD-11 `ResenasPublicas`. Lo que ve cualquiera: sin autor y sin estado interno.</summary>
    Task<Resultado<PaginaDeResenas>> ResenasPublicasAsync(
        Guid perfilPrestadorId, string? cursor, CancellationToken ct = default);
}

/// <summary>Códigos de falla propios de este módulo, además de los de <see cref="Fallas"/>.</summary>
public static class FallasResenas
{
    /// <summary>E-403 de CU-16: la elegibilidad no se cumple. La API la traduce a 403 con el motivo.</summary>
    public const string NoElegible = "no_elegible";
}

public enum MotivoDeNoElegibilidad
{
    Ninguno,
    /// <summary>El prestador es la misma persona (o una cuenta ligada). Mensaje neutro a propósito (CU-16 4G.3).</summary>
    Autoresena,
    SinContacto,
    /// <summary>Hay contacto pero no cumplió los 7 días (CU-16 4B).</summary>
    VentanaDeContacto,
    /// <summary>Ya reseñó a este prestador por contacto en los últimos 90 días (RN-S5-02).</summary>
    TopeDe90Dias,
    CitaSinRealizar,
    /// <summary>
    /// Falto el CLIENTE: el prestador marco que no se presento y el cliente no lo desmintio.
    /// «Cita no_asistio del buscador: No. No se presento» (S5 seccion 3).
    /// </summary>
    CitaNoAsistio,
    /// <summary>
    /// Cada parte acusa a la otra (decision de Pablo, 11-nov-2026). La resena se bloquea de
    /// inmediato y la cita queda en la cola interna de revision: con dos versiones opuestas y
    /// ninguna prueba, publicar la de quien llegue primero seria darle la razon.
    /// </summary>
    CitaEnDisputa,
    /// <summary>
    /// La cita ya es realizada, pero el buscador aún puede reportar que el prestador no llegó
    /// (spec 2026-12-23, 3.2). La reseña de servicio espera a que cierre esa ventana de 7 días.
    /// </summary>
    VentanaDeAcusacionAbierta,
    /// <summary>
    /// El buscador reporto que el prestador no llego y el prestador aun puede responder (decision
    /// de Pablo, 24-dic-2026). La reseña de inasistencia espera: publicada antes, seguiria visible
    /// aunque la cita terminara en disputa.
    /// </summary>
    EsperandoRespuestaDelPrestador,
    /// <summary>Cuenta que no es de buscador, o con el correo sin verificar (P1).</summary>
    CuentaNoHabilitada,
}

/// <summary>
/// Respuesta de API-47. `ContactoId` es el contacto con el que se publicaría; `PuedeDesde` es la
/// fecha exacta en que se cumpliría la condición que falta (CU-16 4B.2), si hay una fecha.
///
/// `Tipo` es lo que se podra publicar: con el prestador ausente, la resena es LIMITADA (CU-16
/// flujo 4C) y nace marcada como <see cref="TipoResena.Inasistencia"/>. No es un detalle de
/// presentacion: se guarda en la fila, porque de ahi sale el rotulo que la ficha muestra.
/// </summary>
public sealed record ResultadoElegibilidad(
    bool Elegible,
    Guid? ContactoId,
    MotivoDeNoElegibilidad Motivo,
    string? Mensaje,
    DateTime? PuedeDesde,
    TipoResena Tipo = TipoResena.Servicio);

public sealed record PublicarResenaCmd(
    Guid BuscadorId,
    Guid ContactoId,
    int Calificacion,
    string Comentario,
    IReadOnlyList<string>? Aspectos,
    /// <summary>CU-16 4E.3: si el chequeo de datos personales avisó, enviar igual.</summary>
    bool EnviarIgual,
    /// <summary>CC-04. Obligatoria: sin ella no hay forma de distinguir un reintento de un segundo envío.</summary>
    string Clave);

public sealed record EditarResenaCmd(
    Guid ResenaId,
    Guid AutorId,
    int Calificacion,
    string Comentario,
    IReadOnlyList<string>? Aspectos,
    bool EnviarIgual);

/// <summary>
/// Desenlace de publicar o editar. Exactamente una de estas dos cosas: la reseña (nueva, o ya
/// existente si fue un reintento: `YaExistia`), o la advertencia de datos personales pidiendo
/// confirmación (CU-16 4E.2), con los fragmentos señalados.
/// </summary>
public sealed record ResultadoPublicacion(
    ResenaDto? Resena,
    bool YaExistia,
    IReadOnlyList<string> DatosPersonalesDetectados)
{
    public bool RequiereConfirmacion => Resena is null;
}

/// <summary>Lo que ve su AUTOR: incluye el plazo de edición y el estado.</summary>
public sealed record ResenaDto(
    Guid Id,
    Guid PerfilPrestadorId,
    int Calificacion,
    string Comentario,
    IReadOnlyList<string> Aspectos,
    TipoResena Tipo,
    EstadoResena Estado,
    bool Editada,
    DateTime PublicadaEn,
    DateTime EditableHasta);

public sealed record RespuestaPublicaDto(string Texto, DateTime PublicadaEn, DateTime? EditadaEn);

/// <summary>
/// De dónde salió el derecho a reseñar. Es lo ÚNICO del contacto que sale hacia fuera: decir
/// "hubo cita" o "no la hubo" no permite cruzar a nadie con nada, mientras que el id del
/// contacto o la fecha de la cita sí (CU-16 §7).
///
/// `Directo` es la decisión de Pablo del 11-nov-2026: la reseña de quien marcó "ya me atendió"
/// se rotula «contacto directo, sin cita», para que quien la lee sepa que ZASS! no vio ese
/// servicio pasar por su agenda.
///
/// Los nombres evitan a propósito las palabras "contacto" y "estado": lo público se comprueba
/// leyendo los BYTES de la respuesta, y esas pruebas prohíben que aparezcan.
/// </summary>
public enum OrigenDeResena { Cita, Directo }

/// <summary>
/// Lo que ve CUALQUIERA. Lo que NO tiene es lo importante (CU-16 §7 y RN-S1-07): ni autor, ni
/// su correo, ni el estado interno, ni el contacto o la cita que la habilitó. El `Origen` dice
/// si hubo cita o no, y nada más que eso.
/// </summary>
public sealed record ResenaPublicaDto(
    Guid Id,
    int Calificacion,
    string Comentario,
    IReadOnlyList<string> Aspectos,
    TipoResena Tipo,
    OrigenDeResena Origen,
    bool Editada,
    DateTime PublicadaEn,
    RespuestaPublicaDto? Respuesta);

/// <summary>
/// Una reseña MIA (API-65): lo que necesita su autor para reconocerla, saber a quién se la dejó
/// y si todavía puede cambiarla. Lleva el estado porque una reseña retirada en moderación sigue
/// siendo suya y merece explicación, no desaparecer sin más.
/// </summary>
public sealed record MiResenaDto(
    Guid Id,
    string PerfilNombre,
    string PerfilSlug,
    int Calificacion,
    string Comentario,
    IReadOnlyList<string> Aspectos,
    TipoResena Tipo,
    OrigenDeResena Origen,
    EstadoResena Estado,
    bool Editada,
    DateTime PublicadaEn,
    DateTime EditableHasta);

public sealed record PaginaDeResenas(
    IReadOnlyList<ResenaPublicaDto> Resenas, string? SiguienteCursor);
