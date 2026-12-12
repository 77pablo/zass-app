using Microsoft.EntityFrameworkCore;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Suscripciones;

namespace Zass.Infraestructura.Datos.Repositorios;

/// <summary>JQ-28 · TBL-34. Los cupones para el panel interno. Sin borrar: no hay metodo para eso.</summary>
public sealed class RepositorioCuponesEfCore : IRepositorioCupones
{
    private readonly ZassDbContext _ctx;

    public RepositorioCuponesEfCore(ZassDbContext ctx) => _ctx = ctx;

    // Los que vencen mas tarde, primero: los vigentes quedan arriba.
    public async Task<IReadOnlyList<Cupon>> ListarAsync(CancellationToken ct = default) =>
        await _ctx.Cupones.AsNoTracking()
            .OrderByDescending(c => c.VenceEn).ThenBy(c => c.Codigo)
            .ToListAsync(ct);

    public Task<Cupon?> PorCodigoAsync(string codigo, CancellationToken ct = default) =>
        _ctx.Cupones.FirstOrDefaultAsync(c => c.Codigo == codigo, ct);

    public void Agregar(Cupon cupon) => _ctx.Cupones.Add(cupon);
}
