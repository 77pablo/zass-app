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
/// MOD-03. Lo que el catalogo necesita de la base: TBL-07, TBL-08 y TBL-09.
///
/// No hay aqui ni una sola operacion que lea TBL-05: el catalogo es un modulo hoja
/// (dependencias-entre-modulos.md) y debe quedarse asi. El rubro del perfil y el tope
/// de servicios del plan los pasa quien compone, no los busca este modulo.
/// </summary>
public interface IRepositorioCatalogo
{
    /// <summary>API-02. Solo rubros activos. Con texto, filtra para el autocompletado.</summary>
    Task<IReadOnlyList<Rubro>> RubrosActivosAsync(
        string? texto, int limite, CancellationToken ct = default);

    Task<Rubro?> RubroActivoPorIdAsync(short rubroId, CancellationToken ct = default);

    /// <summary>
    /// Un rubro por identificador, ACTIVO O NO. Una ficha publicada tiene que poder decir en
    /// que rubro esta aunque el equipo apague despues ese rubro del selector.
    /// </summary>
    Task<Rubro?> RubroPorIdAsync(short rubroId, CancellationToken ct = default);

    /// <summary>
    /// Por codigo, que es como lo pide API-01: `?rubro=corretaje` y no `?rubro=1`. Un
    /// enlace a una busqueda se comparte y se lee, y el identificador numerico ademas
    /// ataria las URLs publicas al orden en que se sembro el catalogo.
    /// </summary>
    Task<Rubro?> RubroActivoPorCodigoAsync(string codigo, CancellationToken ct = default);

    /// <summary>API-03. Los del catalogo del equipo; los que agrego un prestador no se sugieren.</summary>
    Task<IReadOnlyList<Servicio>> ServiciosDeCatalogoAsync(
        short rubroId, CancellationToken ct = default);

    /// <summary>Servicios de catalogo cuyo nombre contiene el texto, de cualquier rubro.</summary>
    Task<IReadOnlyList<Servicio>> BuscarServiciosAsync(
        string texto, int limite, CancellationToken ct = default);

    /// <summary>
    /// Los servicios de esos identificadores, en UNA consulta.
    ///
    /// Validar una lista de veinte servicios preguntando uno por uno serian veinte
    /// consultas en el guardado del perfil; el puerto ofrece el lote para que quien lo
    /// implemente no acabe haciendo el bucle igual (misma razon que VigentesEntreAsync).
    /// </summary>
    Task<IReadOnlyList<Servicio>> ServiciosPorIdsAsync(
        IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>
    /// Un servicio del rubro con ese nombre ya normalizado, sea del catalogo o agregado
    /// por alguien. Evita que "Tasacion" y "tasacion " se conviertan en dos servicios.
    /// </summary>
    Task<Servicio?> ServicioPorNombreAsync(
        short rubroId, string nombreNormalizado, CancellationToken ct = default);

    /// <summary>TBL-09 completo de un prestador, activos e inactivos.</summary>
    Task<IReadOnlyList<PrestadorServicio>> OfertaDePrestadorAsync(
        Guid perfilPrestadorId, CancellationToken ct = default);

    /// <summary>Lo que MOD-06 necesita para agendar: duracion y modo. Con el servicio incluido.</summary>
    Task<PrestadorServicio?> OfertaPorIdAsync(Guid id, CancellationToken ct = default);

    void AgregarServicio(Servicio servicio);
    void AgregarOferta(PrestadorServicio oferta);
}
