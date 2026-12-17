using Microsoft.EntityFrameworkCore;
using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Catalogo;

namespace Zass.Infraestructura.Datos.Repositorios;

/// <summary>
/// MOD-03 contra PostgreSQL.
///
/// Las busquedas por texto (API-02 y API-88) comparan con Texto.ClaveDeNombre y no con
/// <c>EF.Functions.ILike</c> a proposito: ILIKE interpreta <c>%</c> y <c>_</c> como
/// comodines, asi que un <c>?q=%</c> en API-02 devolveria el catalogo entero y un nombre
/// de servicio con un guion bajo dejaria de encontrarse a si mismo. El texto que escribe una persona no
/// puede llegar a un patron sin escapar.
/// </summary>
public sealed class RepositorioCatalogoEfCore : IRepositorioCatalogo
{
    private readonly ZassDbContext _ctx;
    public RepositorioCatalogoEfCore(ZassDbContext ctx) => _ctx = ctx;

    /// <summary>
    /// Sin texto, igual que siempre: los activos por nombre, en SQL.
    ///
    /// Con texto, la comparacion se hace en C# con Texto.ClaveDeNombre y no en la base:
    /// en produccion (locale C) lower() no plega «Ó», y aunque la plegara, «tasacion» no
    /// esta dentro de «tasación». Los rubros no tienen columna normalizada, pero son pocos
    /// (decenas) y se leen enteros. El codigo ya es minusculas sin tildes, asi que se compara
    /// tal cual contra la clave.
    /// </summary>
    public async Task<IReadOnlyList<Rubro>> RubrosActivosAsync(
        string? texto, int limite, CancellationToken ct = default)
    {
        var activos = _ctx.Rubros.Where(r => r.Activo).OrderBy(r => r.Nombre);

        if (string.IsNullOrWhiteSpace(texto))
            return await activos.Take(limite).ToListAsync(ct);

        var clave = Texto.ClaveDeNombre(texto);
        if (clave.Length == 0) return Array.Empty<Rubro>();

        return (await activos.ToListAsync(ct))
            .Where(r => Texto.ClaveDeNombre(r.Nombre).Contains(clave, StringComparison.Ordinal)
                        || r.Codigo.Contains(clave, StringComparison.Ordinal))
            .Take(limite)
            .ToList();
    }

    public Task<Rubro?> RubroActivoPorIdAsync(short rubroId, CancellationToken ct = default) =>
        _ctx.Rubros.FirstOrDefaultAsync(r => r.Id == rubroId && r.Activo, ct);

    public Task<Rubro?> RubroPorIdAsync(short rubroId, CancellationToken ct = default) =>
        _ctx.Rubros.FirstOrDefaultAsync(r => r.Id == rubroId, ct);

    public Task<Rubro?> RubroActivoPorCodigoAsync(
        string codigo, CancellationToken ct = default)
    {
        var buscado = codigo.Trim().ToLower();
        return _ctx.Rubros.FirstOrDefaultAsync(r => r.Activo && r.Codigo == buscado, ct);
    }

    public async Task<IReadOnlyList<Servicio>> ServiciosDeCatalogoAsync(
        short rubroId, CancellationToken ct = default) =>
        await _ctx.Servicios
            .Where(s => s.RubroId == rubroId && s.EsCatalogo)
            .OrderBy(s => s.Nombre)
            .ToListAsync(ct);

    /// <summary>
    /// Contra la columna normalizada, con la misma clave en los dos lados: «tasacion»,
    /// «TASACIÓN» y «Tasación» encuentran «Tasación comercial» sin depender del locale.
    /// </summary>
    public async Task<IReadOnlyList<Servicio>> BuscarServiciosAsync(
        string texto, int limite, CancellationToken ct = default)
    {
        var clave = Texto.ClaveDeNombre(texto);
        if (clave.Length == 0) return Array.Empty<Servicio>();

        return await _ctx.Servicios
            .Include(s => s.Rubro)
            .Where(s => s.EsCatalogo && s.Rubro!.Activo &&
                        s.NombreNormalizado.Contains(clave))
            .OrderBy(s => s.Nombre)
            .Take(limite)
            .ToListAsync(ct);
    }

    /// <summary>Un solo <c>WHERE id = ANY(...)</c>, no una consulta por servicio.</summary>
    public async Task<IReadOnlyList<Servicio>> ServiciosPorIdsAsync(
        IReadOnlyCollection<int> ids, CancellationToken ct = default) =>
        await _ctx.Servicios.Where(s => ids.Contains(s.Id)).ToListAsync(ct);

    /// <summary>
    /// Igualdad exacta contra la columna normalizada, sin <c>lower()</c> por medio.
    /// Quien normaliza es Texto.ClaveDeNombre, en C#: en este cluster (locale C)
    /// lower() solo plega ASCII, asi que apoyar la regla en la base la dejaba atada al
    /// locale del servidor.
    /// </summary>
    public Task<Servicio?> ServicioPorNombreAsync(
        short rubroId, string nombreNormalizado, CancellationToken ct = default) =>
        _ctx.Servicios.FirstOrDefaultAsync(
            s => s.RubroId == rubroId && s.NombreNormalizado == nombreNormalizado, ct);

    public async Task<IReadOnlyList<PrestadorServicio>> OfertaDePrestadorAsync(
        Guid perfilPrestadorId, CancellationToken ct = default) =>
        await _ctx.PrestadorServicios
            .Include(o => o.Servicio)
            .Where(o => o.PerfilPrestadorId == perfilPrestadorId)
            .ToListAsync(ct);

    public Task<PrestadorServicio?> OfertaPorIdAsync(Guid id, CancellationToken ct = default) =>
        _ctx.PrestadorServicios
            .Include(o => o.Servicio)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    public void AgregarServicio(Servicio servicio) => _ctx.Servicios.Add(servicio);

    public void AgregarOferta(PrestadorServicio oferta) => _ctx.PrestadorServicios.Add(oferta);
}
