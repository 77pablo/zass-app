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
/// Una transaccion por caso de uso. Quien orquesta decide cuando se confirma; los
/// repositorios solo acumulan cambios.
/// </summary>
/// <summary>
/// JQ-28 · TBL-34. Los cupones vistos desde el panel interno: listar, buscar uno y agregar.
/// No se borran nunca (trazabilidad): apagar uno es cambiar <c>Activo</c> y guardar.
/// El canje y el cobro NO pasan por aqui; siguen en <see cref="IRepositorioSuscripciones"/>.
/// </summary>
public interface IRepositorioCupones
{
    Task<IReadOnlyList<Cupon>> ListarAsync(CancellationToken ct = default);
    Task<Cupon?> PorCodigoAsync(string codigo, CancellationToken ct = default);
    void Agregar(Cupon cupon);
}
