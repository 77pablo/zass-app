using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Suscripciones;

/// <summary>
/// MOD-13 - S7. El cobro de la mensualidad, con la pasarela detras de un puerto.
///
/// <para>
/// Lo que este servicio NO hace, y es deliberado: no sabe quien cobra. No hay aqui ni un
/// nombre de pasarela, ni un token, ni una direccion de internet. Todo eso vive en el
/// adaptador de <see cref="IPasarelaDePagos"/>. El dia que Pablo elija entre Transbank,
/// Flow y Mercado Pago, este archivo no cambia.
/// </para>
///
/// <para>
/// Lo que SI hace, y tampoco puede estar en el adaptador: fijar el precio. El monto se
/// calcula y se guarda ANTES de salir a internet, y lo que conteste la pasarela se
/// compara contra ese numero guardado. Sin eso, quien manipule la vuelta del navegador
/// compra un mes por un peso.
/// </para>
/// </summary>
public sealed partial class ServicioCobros : IServicioCobros
{
    /// <summary>
    /// Lo que se le cobra a la persona cada vez. Un mes, siempre. No hay plan anual ni
    /// descuento por pagar varios meses: lo prometido es «cancela cuando quieras», y
    /// cobrar seis meses por adelantado lo volveria mentira.
    /// </summary>
    public const short MesesPorCobro = 1;

    /// <summary>
    /// Mientras un intento con cupon siga Pendiente y tenga menos de esto, no se abre otro con
    /// cupon para el mismo perfil. Es la reserva del cupo fundador (25 min) con margen.
    /// </summary>
    public static readonly TimeSpan VentanaDeIntentoConCupon = TimeSpan.FromMinutes(30);

    private readonly IRepositorioSuscripciones _repo;
    private readonly IServicioSuscripciones _suscripciones;
    private readonly IPasarelaDePagos _pasarela;
    private readonly IUnidadDeTrabajo _trabajo;
    private readonly IRelojSistema _reloj;
    private readonly IAuditor _auditor;

    public ServicioCobros(
        IRepositorioSuscripciones repo, IServicioSuscripciones suscripciones,
        IPasarelaDePagos pasarela, IUnidadDeTrabajo trabajo, IRelojSistema reloj,
        IAuditor auditor)
    {
        _repo = repo;
        _suscripciones = suscripciones;
        _pasarela = pasarela;
        _trabajo = trabajo;
        _reloj = reloj;
        _auditor = auditor;
    }

    /// <summary>
    /// Los codigos se escriben en mayusculas y sin espacios. Quien escribe su cupon en un
    /// telefono no tiene por que acertar con las mayusculas.
    /// </summary>
    public static string NormalizarCupon(string codigo) =>
        codigo.Trim().ToUpperInvariant();

    // Cada seccion del caso de uso vive en ServicioCobros.<Seccion>.cs (partial).
}
