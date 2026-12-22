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
    /// <summary>
    /// Umbral de similitud de trigramas (pg_trgm) para tolerar erratas en la busqueda del
    /// catalogo: «tasacion comercila» encuentra «Tasación comercial». Permisivo a proposito
    /// (el defecto de Postgres es 0.6); se puede subir si entra ruido. Es un valor de producto:
    /// hay una prueba con este literal para que moverlo no pase inadvertido.
    /// </summary>
    public const double UmbralSimilitud = 0.3;

    /// <summary>
    /// Largo minimo de una palabra escrita para activar el parecido por trigramas. Con menos,
    /// solo subcadena exacta: dos o una letra se parecen a demasiados nombres y meterian medio
    /// catalogo.
    /// </summary>
    public const int LargoMinimoFuzzy = 3;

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

        var palabras = clave.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Replace("\\", "").Replace("%", "").Replace("_", ""))
            .Where(p => p.Length > 0)
            .ToArray();
        if (palabras.Length == 0) return Array.Empty<Rubro>();

        // 1) Exacto/subcadena, por palabra (igual que antes, pero en la base con normalizar_texto).
        //    Es PRECISO: «contab» trae solo «Contabilidad», sin ruido. Se quitan los metacaracteres
        //    de LIKE de cada palabra (% _ \), porque el patron se arma a mano con '%'||palabra||'%'.
        var exactos = await _ctx.Rubros.FromSqlInterpolated($"""
            SELECT r.*
            FROM rubros r
            WHERE r.activo
              AND NOT EXISTS (
                  SELECT 1 FROM unnest({palabras}::text[]) AS w(palabra)
                  WHERE NOT (
                      normalizar_texto(r.nombre) LIKE '%' || palabra || '%'
                      OR r.codigo LIKE '%' || palabra || '%'
                  )
              )
            ORDER BY r.nombre
            LIMIT {limite}
            """).AsNoTracking().ToListAsync(ct);

        if (exactos.Count > 0) return exactos;

        // 2) RESPALDO (pg_trgm): solo si lo exacto no encontro nada. Asi «contruccion» (con errata)
        //    igual encuentra «Arquitectura y construcción», sin que el parecido —permisivo, 0.3—
        //    sobre nombres cortos de rubro meta ruido en las busquedas limpias. Mismas constantes
        //    que los servicios (una sola fuente, ya con candado).
        return await _ctx.Rubros.FromSqlInterpolated($"""
            SELECT r.*
            FROM rubros r
            WHERE r.activo
              AND NOT EXISTS (
                  SELECT 1 FROM unnest({palabras}::text[]) AS w(palabra)
                  WHERE NOT (length(palabra) >= {LargoMinimoFuzzy} AND (
                          word_similarity(palabra, normalizar_texto(r.nombre)) >= {UmbralSimilitud}::real
                       OR word_similarity(palabra, r.codigo) >= {UmbralSimilitud}::real))
              )
            ORDER BY (
                SELECT avg(word_similarity(palabra, normalizar_texto(r.nombre)))
                FROM unnest({palabras}::text[]) AS w(palabra)
            ) DESC, r.nombre
            LIMIT {limite}
            """).AsNoTracking().ToListAsync(ct);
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
    /// Busqueda tolerante del catalogo (API-88, API-02). Sigue comparando contra la columna
    /// normalizada con la misma clave que el resto («tasacion», «TASACIÓN» y «Tasación» encuentran
    /// «Tasación comercial» sin depender del locale), y ADEMAS:
    ///  - trocea la consulta en PALABRAS: el orden no importa, «comercial tasacion» encuentra
    ///    «Tasación comercial», y hay que cumplir todas (NOT EXISTS sobre unnest, como el API-63);
    ///  - cada palabra casa por subcadena exacta O, si tiene al menos <see cref="LargoMinimoFuzzy"/>
    ///    letras, por parecido de trigramas (pg_trgm, <c>word_similarity</c>), que tolera erratas:
    ///    «acondicinado» encuentra «...acondicionado».
    ///
    /// El parecido (word_similarity) no se puede expresar en LINQ, asi que se piden los ids
    /// ordenados por relevancia en SQL y luego se cargan las entidades con su rubro.
    ///
    /// Se quitan de cada palabra los metacaracteres de LIKE (<c>% _ \</c>): la clave NO los escapa,
    /// y el patron se arma a mano con <c>'%'||palabra||'%'</c>. Sin esto un <c>?q=%</c> seria un
    /// comodin y devolveria el catalogo entero (la razon por la que este repo evitaba el LIKE crudo).
    /// Ningun nombre del catalogo los lleva, asi que quitarlos no pierde resultados.
    /// </summary>
    public async Task<IReadOnlyList<Servicio>> BuscarServiciosAsync(
        string texto, int limite, CancellationToken ct = default)
    {
        var clave = Texto.ClaveDeNombre(texto);
        if (clave.Length == 0) return Array.Empty<Servicio>();

        var palabras = clave.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => p.Replace("\\", "").Replace("%", "").Replace("_", ""))
            .Where(p => p.Length > 0)
            .ToArray();
        if (palabras.Length == 0) return Array.Empty<Servicio>();

        var servicios = await _ctx.Servicios.FromSqlInterpolated($"""
            SELECT s.*
            FROM servicios s
            JOIN rubros r ON r.id = s.rubro_id
            WHERE s.es_catalogo AND r.activo
              AND NOT EXISTS (
                  SELECT 1 FROM unnest({palabras}::text[]) AS w(palabra)
                  WHERE NOT (
                      s.nombre_normalizado LIKE '%' || palabra || '%'
                      OR (length(palabra) >= {LargoMinimoFuzzy}
                          AND word_similarity(palabra, s.nombre_normalizado) >= {UmbralSimilitud}::real)
                  )
              )
            ORDER BY (
                SELECT avg(GREATEST(
                    CASE WHEN s.nombre_normalizado LIKE '%' || palabra || '%' THEN 1.0 ELSE 0 END,
                    word_similarity(palabra, s.nombre_normalizado)
                ))
                FROM unnest({palabras}::text[]) AS w(palabra)
            ) DESC, s.nombre
            LIMIT {limite}
            """).AsNoTracking().ToListAsync(ct);

        if (servicios.Count == 0) return servicios;

        // El rubro se trae aparte y se enlaza en memoria: FromSql con ORDER BY y LIMIT no admite
        // componer un Include sin arriesgar que se pierda el orden pedido.
        var rubroIds = servicios.Select(s => s.RubroId).Distinct().ToList();
        var rubros = await _ctx.Rubros.Where(r => rubroIds.Contains(r.Id)).AsNoTracking().ToListAsync(ct);
        var porRubro = rubros.ToDictionary(r => r.Id);
        foreach (var s in servicios)
            s.Rubro = porRubro.GetValueOrDefault(s.RubroId);

        return servicios;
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
