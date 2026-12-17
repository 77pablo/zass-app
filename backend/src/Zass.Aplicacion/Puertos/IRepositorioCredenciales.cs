using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>MOD-02 - Credenciales (TBL-12, TBL-13, TBL-14, TBL-15).</summary>
public interface IRepositorioCredenciales
{
    /// <summary>Las de un prestador con su entidad y sus documentos, la mas nueva primero.</summary>
    Task<IReadOnlyList<Credencial>> DePrestadorAsync(
        Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>Las que el publico puede ver: todas menos los borradores.</summary>
    Task<IReadOnlyList<Credencial>> PublicasDePrestadorAsync(
        Guid perfilPrestadorId, CancellationToken ct = default);

    Task<Credencial?> PorIdAsync(Guid id, CancellationToken ct = default);

    Task<int> ContarDePrestadorAsync(Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>
    /// Si tiene alguna credencial con el sello VIGENTE hoy: verificada y con <c>vence_en</c> nulo o
    /// &gt;= <paramref name="hoy"/> (Credencial.TieneSelloVigente). Auditoría 22-nov-2026.
    /// </summary>
    Task<bool> TieneVerificadaAsync(Guid perfilPrestadorId, DateOnly hoy, CancellationToken ct = default);

    /// <summary>
    /// CS-06: las verificadas con <c>vence_en &lt; hoy</c>, con el usuario dueño del perfil para
    /// avisarle. Sin seguimiento: el cambio lo hace <see cref="VencerSiCorrespondeAsync"/>.
    /// </summary>
    Task<IReadOnlyList<CredencialPorVencer>> VerificadasPasadasDeFechaAsync(
        DateOnly hoy, int limite, CancellationToken ct = default);

    /// <summary>
    /// CS-06 en UNA sentencia condicional: la pasa a vencida solo si SIGUE verificada y pasada de
    /// fecha. Devuelve si la cambió. Así una edición simultánea del prestador no se pisa.
    /// </summary>
    Task<bool> VencerSiCorrespondeAsync(Guid credencialId, DateOnly hoy, CancellationToken ct = default);

    void Agregar(Credencial credencial);
    void Eliminar(Credencial credencial);

    /// <summary>
    /// JQ-9. Un documento nuevo de una credencial ya guardada. Va por aquí y no por
    /// <c>credencial.Documentos.Add</c>: con el id ya puesto, el seguimiento de cambios lo tomaría
    /// por una fila existente e intentaría actualizarla.
    /// </summary>
    void AgregarDocumento(DocumentoCredencial documento);

    void QuitarDocumento(DocumentoCredencial documento);

    Task<EntidadCertificadora?> EntidadActivaPorIdAsync(short id, CancellationToken ct = default);

    /// <summary>Por nombre sin distinguir mayusculas: "Universidad de la Frontera" y "universidad de la frontera" son la misma.</summary>
    Task<EntidadCertificadora?> EntidadPorNombreAsync(string nombre, CancellationToken ct = default);

    void AgregarEntidad(EntidadCertificadora entidad);

    // ---- Cola del Verificador (CU-06, CC-03) ----

    /// <summary>
    /// La cola: en revisión, sin esperar al prestador, que NO sean del propio verificador
    /// (RN-S2-09) y sin las que otro tiene reservadas y vigentes. Más antigua primero. Con su
    /// perfil, entidad y documentos.
    /// </summary>
    Task<IReadOnlyList<Credencial>> ColaAsync(
        Guid verificadorId, DateTime ahora, CancellationToken ct = default);

    /// <summary>La credencial con su perfil (para saber de quién es y cómo se llama).</summary>
    Task<Credencial?> PorIdParaRevisionAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// CC-03. Reserva ATÓMICA en una sola sentencia: gana quien la encuentre libre (o vencida, o
    /// ya suya). Devuelve falso si perdió la carrera, no era revisable o es una cuenta propia. Es una
    /// condición dentro del UPDATE y no un "leer y luego escribir": con dos verificadores a la vez,
    /// PostgreSQL serializa por la fila y el segundo reevalúa la condición ya con la reserva puesta.
    /// </summary>
    Task<bool> ReservarAsync(
        Guid credencialId, Guid verificadorId, DateTime ahora, DateTime hasta,
        CancellationToken ct = default);

    /// <summary>
    /// Consume la reserva vigente de este verificador, de forma atómica. Solo una llamada concurrente
    /// puede ganarla: así dos resoluciones simultáneas de la misma credencial (dos pestañas) no
    /// pueden ganar las dos.
    /// </summary>
    Task<bool> ConsumirReservaAsync(
        Guid credencialId, Guid verificadorId, DateTime ahora, CancellationToken ct = default);

    /// <summary>
    /// Registra una decisión. Explícito y no "agregarla a la lista de la credencial": su Id ya viene
    /// puesto, y EF toma un Guid con valor por una fila que YA existe (UPDATE de 0 filas y un error
    /// de concurrencia en vez de un INSERT).
    /// </summary>
    void AgregarVerificacion(Verificacion verificacion);
}
