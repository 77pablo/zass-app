using Microsoft.EntityFrameworkCore;
using Zass.Aplicacion.Puertos;

namespace Zass.Infraestructura.Datos.Repositorios;

/// <summary>
/// MOD-05 contra PostgreSQL. La consulta de CU-08, escrita a mano.
///
/// <b>Por que SQL y no LINQ.</b> `ubicacion_exacta` es una columna `geography` generada por
/// la base y deliberadamente fuera del modelo de EF Core (migracion
/// `UbicacionFueraDelModelo`), asi que ninguna consulta LINQ la ve. Y las funciones de
/// PostGIS que esto necesita —`ST_Distance`, `ST_SetSRID`, `ST_MakePoint`— no tienen
/// traduccion sin el paquete espacial de Npgsql, que `Zass.Dominio` no admite.
///
/// <b>Los cuatro filtros duros del paso 5 de CU-08 van DENTRO del SQL</b>, no sobre el
/// resultado: perfil publicado, rubro, cobertura de la zona y suscripcion vigente. Si el
/// de suscripcion se aplicara despues, una pagina de 20 podria devolver 3, y el cursor
/// quedaria apuntando a un sitio que no existe.
///
/// <b>La duplicacion que esto crea, y como se vigila.</b> La condicion de vigencia
/// —estado en (Prueba, Activa) y fecha futura— vive en C# dentro de MOD-13 y otra vez
/// aqui en SQL. No hay forma de evitarlo sin renunciar al filtro en la base. Hay una
/// prueba de integracion que compara las dos puntas.
///
/// <b>El orden.</b> Verificado primero, luego reputacion PUBLICA, luego numero de resenas,
/// luego el identificador. Y por distancia, el TRAMO que se muestra y no los metros
/// exactos (ver <see cref="IRepositorioBusqueda"/>). La reputacion que ordena es
/// <c>reputacion_orden</c>, que vale -1 con menos de 3 resenas (RN-S5-11): ordenar por el
/// promedio guardado hacia que un 5,0 de 2 resenas, que la pantalla no muestra, pasara
/// delante de un 4,6 de 12. El mismo criterio esta en las dos consultas y, por la forma
/// en que el cursor es una tupla, tiene que estar identico en el ORDER BY y en el cursor.
/// </summary>
public sealed class RepositorioBusquedaEfCore : IRepositorioBusqueda
{
    private readonly ZassDbContext _ctx;
    public RepositorioBusquedaEfCore(ZassDbContext ctx) => _ctx = ctx;

    public async Task<IReadOnlyList<FilaDeBusqueda>> PorDistanciaAsync(
        CriteriosDeConsulta c, double latitud, double longitud, int radioMetros,
        PosicionDeBusqueda? desde, CancellationToken ct = default)
    {
        // Con cursor nulo, las condiciones de abajo se vuelven verdaderas y sirven de
        // primera pagina: hay una sola consulta y no dos textos que se desincronicen.
        var hayCursor = desde is not null;
        var cTramo = desde?.Tramo ?? -1;
        var cVerificada = desde is { Verificada: true } ? 1 : 0;
        var cReputacion = desde?.Reputacion ?? -1m;
        var cResenas = desde?.Resenas ?? -1;
        var cId = desde?.Id ?? Guid.Empty;

        var hoy = Zass.Dominio.Comun.HoraDeChile.DiaLocal(c.Ahora);
        return await _ctx.Set<FilaDeBusqueda>().FromSqlInterpolated($"""
            WITH punto AS (
                SELECT ST_SetSRID(ST_MakePoint({longitud}, {latitud}), 4326)::geography AS g
            ),
            base AS (
                SELECT
                    p.id                                        AS id,
                    p.slug                                      AS slug,
                    p.nombre_publico                            AS nombre_publico,
                    p.descripcion                               AS descripcion,
                    p.url_foto                                  AS url_foto,
                    p.rubro_id                                  AS rubro_id,
                    etiqueta_de_zona(zp.nombre, zp.comuna, zp.tipo)       AS zona_principal,
                    p.promedio_calificacion                     AS promedio_calificacion,
                    CASE WHEN p.total_resenas >= 3
                         THEN COALESCE(p.promedio_calificacion, -1)
                         ELSE -1 END                            AS reputacion_orden,
                    p.total_resenas                             AS total_resenas,
                    EXISTS (
                        SELECT 1 FROM credenciales cr
                        WHERE cr.perfil_prestador_id = p.id
                          AND cr.estado = 'Verificada'
                          -- Sello vigente: Credencial.TieneSelloVigente (auditoría 22-nov-2026).
                          AND (cr.vence_en IS NULL OR cr.vence_en >= {hoy})
                    )                                           AS tiene_verificada,
                    d.metros                                    AS metros,
                    tramo_de_distancia(d.metros)                AS tramo
                FROM perfiles_prestador p
                -- RN-S3-09. Filtro duro, no penalizacion de orden: sin suscripcion
                -- vigente el perfil DESAPARECE. Es un JOIN y no un EXISTS para que el
                -- planificador pueda usarlo como filtro principal.
                JOIN suscripciones s
                     ON s.perfil_prestador_id = p.id
                    AND s.estado IN ('Prueba', 'Activa')
                    AND s.vigente_hasta > {c.Ahora}
                -- La zona principal, para mostrarla y para el centroide de respaldo.
                LEFT JOIN coberturas cpp
                     ON cpp.perfil_prestador_id = p.id AND cpp.es_principal
                LEFT JOIN zonas zp ON zp.id = cpp.zona_id
                -- Sin punto exacto se mide al centro de su zona principal, que es lo que
                -- manda el flujo 4B.4 de CU-03 para quien publico sin direccion
                -- geocodificada. Hoy son todos, porque N-08 no existe.
                CROSS JOIN LATERAL (
                    SELECT ST_Distance(
                        COALESCE(
                            -- Auditoria 17-dic, hallazgo 1: el punto exacto se mide redondeado a
                            -- una celda de 0,01 grados (unos 1,1 km). El punto de quien busca es
                            -- continuo: sin esto, moviendolo de a metros con el radio fijo se
                            -- encuentra el borde y, con tres bordes, la casa del prestador.
                            ST_SnapToGrid(p.ubicacion_exacta::geometry, 0.01)::geography,
                            ST_SetSRID(ST_MakePoint(zp.centro_longitud, zp.centro_latitud), 4326)::geography
                        ),
                        (SELECT g FROM punto)
                    ) AS metros
                ) d
                WHERE p.estado = 'Publicado'
                  AND p.rubro_id = {c.RubroId}
                  -- Cobertura de la zona buscada, tambien del paso 5 de CU-08: el
                  -- prestador tiene que atender AHI, no solo estar cerca.
                  AND EXISTS (
                        SELECT 1 FROM coberturas cz
                        WHERE cz.perfil_prestador_id = p.id
                          AND cz.zona_id IN (SELECT id FROM zonas_relacionadas({c.ZonaId}))
                  )
                  AND ({c.ServicioId}::int IS NULL OR EXISTS (
                        SELECT 1 FROM prestador_servicios ps
                        WHERE ps.perfil_prestador_id = p.id
                          AND ps.servicio_id = {c.ServicioId}
                          AND ps.activo
                  ))
            )
            SELECT * FROM base
            WHERE metros IS NOT NULL
              AND metros <= {radioMetros}
              AND ({c.SoloVerificados} IS NOT TRUE OR tiene_verificada)
              -- RN-S5-11: el promedio solo es publico con 3 resenas o mas, asi que
              -- filtrar por el fuera de ese caso ocultaria perfiles por un numero que
              -- nadie puede ver.
              AND ({c.CalificacionMinima}::numeric IS NULL
                   OR (total_resenas >= 3
                       AND promedio_calificacion >= {c.CalificacionMinima}))
              -- Keyset sobre (tramo ASC, verificado DESC, reputacion DESC, resenas DESC,
              -- id ASC). Lo que viene DESPUES de la ultima fila servida, comparando la
              -- tupla entera: con las columnas DESC, "despues" significa "menor".
              AND (NOT {hayCursor}
                   OR tramo > {cTramo}
                   OR (tramo = {cTramo} AND (
                         tiene_verificada::int < {cVerificada}
                      OR (tiene_verificada::int = {cVerificada} AND (
                            reputacion_orden < {cReputacion}
                         OR (reputacion_orden = {cReputacion} AND (
                               total_resenas < {cResenas}
                            OR (total_resenas = {cResenas} AND id > {cId}))))))))
            ORDER BY tramo, tiene_verificada DESC, reputacion_orden DESC,
                     total_resenas DESC, id
            LIMIT {c.Limite}
            """).AsNoTracking().ToListAsync(ct);
    }

    /// <summary>
    /// LINQ y no SQL a mano: aqui no hay PostGIS, solo conteos. "Visible" es la misma condicion
    /// que el SQL de la busqueda —publicado y con suscripcion vigente—, y hay una prueba que
    /// compara los conteos con lo que la busqueda devuelve de verdad.
    /// </summary>
    public async Task<ResumenCrudo> ResumenAsync(
        DateTime ahora, int recientes, CancellationToken ct = default)
    {
        var hoy = Zass.Dominio.Comun.HoraDeChile.DiaLocal(ahora);
        var visibles = _ctx.PerfilesPrestador.Where(p =>
            p.Estado == Zass.Dominio.Comun.EstadoPerfil.Publicado
            && _ctx.Suscripciones.Any(s =>
                s.PerfilPrestadorId == p.Id
                && (s.Estado == Zass.Dominio.Comun.EstadoSuscripcion.Prueba
                    || s.Estado == Zass.Dominio.Comun.EstadoSuscripcion.Activa)
                && s.VigenteHasta > ahora));

        var total = await visibles.CountAsync(ct);

        // Cuanta gente hay en una zona, con la MISMA relacion que usa la busqueda (ver zonas_relacionadas):
        // quien cubre una comuna cuenta en sus barrios, y quien cubre un barrio cuenta en su comuna. Si
        // aqui se contara distinto, la portada diria «14 personas en Temuco» y al entrar aparecerian 9.
        // Se cuenta POR PERSONA: alguien que cubre dos barrios de Temuco cuenta una vez en Temuco.
        var cobertura = _ctx.Coberturas.Where(c => visibles.Any(p => p.Id == c.PerfilPrestadorId));
        var directas = cobertura.Select(c => new { c.PerfilPrestadorId, ZonaId = c.ZonaId });
        var haciaLaComuna = cobertura
            .Join(_ctx.Zonas, c => c.ZonaId, z => z.Id, (c, z) => new { c.PerfilPrestadorId, z.PadreId })
            .Where(x => x.PadreId != null)
            .Select(x => new { x.PerfilPrestadorId, ZonaId = x.PadreId!.Value });
        var haciaLosBarrios = cobertura
            .Join(_ctx.Zonas, c => c.ZonaId, z => z.PadreId, (c, z) => new { c.PerfilPrestadorId, ZonaId = z.Id });
        var porZona = await directas.Concat(haciaLaComuna).Concat(haciaLosBarrios)
            .Distinct()
            .GroupBy(x => x.ZonaId)
            .Select(g => new ConteoCrudo(g.Key, g.Count()))
            .ToListAsync(ct);

        // Por region, una vez por persona aunque cubra varias comunas de la misma.
        var porRegion = await cobertura
            .Join(_ctx.Zonas, c => c.ZonaId, z => z.Id, (c, z) => new { c.PerfilPrestadorId, z.Region })
            .Distinct()
            .GroupBy(x => x.Region)
            .Select(g => new ConteoDeRegion(g.Key, g.Count()))
            .ToListAsync(ct);

        var porRubro = await visibles
            .Where(p => p.RubroId != null)
            .GroupBy(p => p.RubroId!.Value)
            .Select(g => new ConteoCrudo(g.Key, g.Count()))
            .ToListAsync(ct);

        // El id desempata cuando dos se publicaron en el mismo instante: sin eso el orden de
        // los empates cambiaria entre una peticion y otra.
        var recientesFilas = await visibles
            .OrderByDescending(p => p.PublicadoEn)
            .ThenBy(p => p.Id)
            .Take(recientes)
            .Select(p => new RecienLlegadoFila(
                p.Slug,
                p.NombrePublico,
                _ctx.Rubros.Where(r => r.Id == p.RubroId).Select(r => r.Nombre).FirstOrDefault(),
                _ctx.Coberturas
                    .Where(c => c.PerfilPrestadorId == p.Id && c.EsPrincipal)
                    .Select(c => c.Zona!.Tipo == Zass.Dominio.Catalogo.TipoDeZona.Barrio
                        ? c.Zona!.Nombre + ", " + c.Zona!.Comuna : c.Zona!.Nombre)
                    .FirstOrDefault(),
                _ctx.Credenciales.Any(cr =>
                    cr.PerfilPrestadorId == p.Id
                    && cr.Estado == Zass.Dominio.Comun.EstadoCredencial.Verificada
                    // Credencial.TieneSelloVigente (auditoría 22-nov-2026).
                    && (cr.VenceEn == null || cr.VenceEn >= hoy)),
                p.UrlFoto))   // JQ-15: la foto publica de JQ-9
            .ToListAsync(ct);

        return new ResumenCrudo(total, porZona, porRubro, recientesFilas, porRegion);
    }

    /// <summary>
    /// CS-08. LINQ y no SQL: no hay distancia que medir. La etiqueta de la zona principal es la
    /// misma que la de los recien llegados («Barrio, Comuna» o la comuna sola).
    /// </summary>
    public async Task<IReadOnlyList<TarjetaFila>> TarjetasPorIdAsync(
        IReadOnlyList<Guid> perfilIds, DateOnly hoy, CancellationToken ct = default)
    {
        if (perfilIds.Count == 0) return Array.Empty<TarjetaFila>();
        var ids = perfilIds.ToArray();

        return await _ctx.PerfilesPrestador.AsNoTracking()
            .Where(p => ids.Contains(p.Id) && p.Estado == Zass.Dominio.Comun.EstadoPerfil.Publicado)
            .Select(p => new TarjetaFila(
                p.Id,
                p.Slug,
                p.NombrePublico,
                p.UrlFoto,
                _ctx.Rubros.Where(r => r.Id == p.RubroId).Select(r => r.Nombre).FirstOrDefault(),
                _ctx.Coberturas
                    .Where(c => c.PerfilPrestadorId == p.Id && c.EsPrincipal)
                    .Select(c => c.Zona!.Tipo == Zass.Dominio.Catalogo.TipoDeZona.Barrio
                        ? c.Zona!.Nombre + ", " + c.Zona!.Comuna : c.Zona!.Nombre)
                    .FirstOrDefault(),
                _ctx.Credenciales.Any(cr =>
                    cr.PerfilPrestadorId == p.Id
                    && cr.Estado == Zass.Dominio.Comun.EstadoCredencial.Verificada
                    // Credencial.TieneSelloVigente (auditoría 22-nov-2026).
                    && (cr.VenceEn == null || cr.VenceEn >= hoy)),
                p.PromedioCalificacion,
                p.TotalResenas))
            .ToListAsync(ct);
    }

    /// <summary>
    /// La barra de busqueda. SQL a mano por lo mismo que la busqueda por distancia: la distancia sale
    /// de PostGIS y el orden depende de ella.
    ///
    /// El texto se compara contra el nombre, el rubro y los servicios, SIN tildes ni mayusculas
    /// (<c>normalizar_texto</c>). Cada palabra escrita es un GRUPO y hay que cumplirlos todos, con
    /// cualquiera de las formas del grupo: «abogado» sirve como «abogado» y como «derecho».
    /// El orden pedido se aplica con CASE y no con cuatro consultas: una sola consulta, un solo filtro
    /// de «visible» que mantener.
    /// </summary>
    public async Task<IReadOnlyList<FilaDeTexto>> PorTextoAsync(
        CriteriosDeTexto c, CancellationToken ct = default)
    {
        var hoy = Zass.Dominio.Comun.HoraDeChile.DiaLocal(c.Ahora);
        return await _ctx.Set<FilaDeTexto>().FromSqlInterpolated($"""
            WITH punto AS (
                SELECT CASE WHEN {c.Latitud}::float8 IS NULL OR {c.Longitud}::float8 IS NULL THEN NULL
                            ELSE ST_SetSRID(ST_MakePoint({c.Longitud}::float8, {c.Latitud}::float8), 4326)::geography
                       END AS g
            ),
            base AS (
                SELECT
                    p.id                                        AS id,
                    p.slug                                      AS slug,
                    p.nombre_publico                            AS nombre_publico,
                    p.descripcion                               AS descripcion,
                    p.url_foto                                  AS url_foto,
                    r.nombre                                    AS rubro_nombre,
                    etiqueta_de_zona(zp.nombre, zp.comuna, zp.tipo)       AS zona_principal,
                    d.metros                                    AS metros,
                    tramo_de_distancia(d.metros)                AS tramo,
                    EXISTS (
                        SELECT 1 FROM credenciales cr
                        WHERE cr.perfil_prestador_id = p.id AND cr.estado = 'Verificada'
                          -- Sello vigente: Credencial.TieneSelloVigente (auditoría 22-nov-2026).
                          AND (cr.vence_en IS NULL OR cr.vence_en >= {hoy})
                    )                                           AS tiene_verificada,
                    p.promedio_calificacion                     AS promedio_calificacion,
                    CASE WHEN p.total_resenas >= 3
                         THEN COALESCE(p.promedio_calificacion, -1)
                         ELSE -1 END                            AS reputacion_orden,
                    p.total_resenas                             AS total_resenas,
                    (SELECT MIN(ps.precio_referencia)
                       FROM prestador_servicios ps
                      WHERE ps.perfil_prestador_id = p.id
                        AND ps.activo AND ps.precio_referencia IS NOT NULL)
                                                                AS precio_desde
                FROM perfiles_prestador p
                -- RN-S3-09: sin suscripcion vigente el perfil DESAPARECE.
                JOIN suscripciones s
                     ON s.perfil_prestador_id = p.id
                    AND s.estado IN ('Prueba', 'Activa')
                    AND s.vigente_hasta > {c.Ahora}
                LEFT JOIN rubros r ON r.id = p.rubro_id
                LEFT JOIN coberturas cpp
                     ON cpp.perfil_prestador_id = p.id AND cpp.es_principal
                LEFT JOIN zonas zp ON zp.id = cpp.zona_id
                CROSS JOIN LATERAL (
                    SELECT ST_Distance(
                        COALESCE(
                            -- Auditoria 17-dic, hallazgo 1: el punto exacto se mide redondeado a
                            -- una celda de 0,01 grados (unos 1,1 km). El punto de quien busca es
                            -- continuo: sin esto, moviendolo de a metros con el radio fijo se
                            -- encuentra el borde y, con tres bordes, la casa del prestador.
                            ST_SnapToGrid(p.ubicacion_exacta::geometry, 0.01)::geography,
                            ST_SetSRID(ST_MakePoint(zp.centro_longitud, zp.centro_latitud), 4326)::geography
                        ),
                        (SELECT g FROM punto)
                    ) AS metros
                ) d
                WHERE p.estado = 'Publicado'
                  AND ({c.ZonaId}::int IS NULL OR EXISTS (
                        SELECT 1 FROM coberturas cz
                        WHERE cz.perfil_prestador_id = p.id AND cz.zona_id IN (SELECT id FROM zonas_relacionadas({c.ZonaId}))
                  ))
                  -- Todos los grupos tienen que cumplirse. Sin texto no hay grupos: entra todo el mundo.
                  AND NOT EXISTS (
                        SELECT 1 FROM (SELECT DISTINCT x.gr FROM unnest({c.Grupos}::int[]) AS x(gr)) gs
                        WHERE NOT EXISTS (
                            SELECT 1 FROM unnest({c.Formas}::text[], {c.Grupos}::int[]) AS a(txt, gr)
                            WHERE a.gr = gs.gr
                              AND (
                                   normalizar_texto(p.nombre_publico) LIKE '%' || a.txt || '%'
                                OR normalizar_texto(COALESCE(r.nombre, '')) LIKE '%' || a.txt || '%'
                                OR EXISTS (
                                     SELECT 1
                                       FROM prestador_servicios ps
                                       JOIN servicios sv ON sv.id = ps.servicio_id
                                      WHERE ps.perfil_prestador_id = p.id
                                        AND ps.activo
                                        AND normalizar_texto(sv.nombre) LIKE '%' || a.txt || '%')
                                -- Tolerancia a erratas (pg_trgm): «gasfiter» mal escrito igual
                                -- encuentra, por parecido de trigramas. Solo para formas de
                                -- >= LargoMinimoFuzzy letras; mismo umbral que el catalogo (una
                                -- sola fuente, ya con candado). La extension pg_trgm la instala la
                                -- migracion del catalogo, sobre la que va apilado este cambio.
                                OR (length(a.txt) >= {RepositorioCatalogoEfCore.LargoMinimoFuzzy} AND (
                                        word_similarity(a.txt, normalizar_texto(p.nombre_publico)) >= {RepositorioCatalogoEfCore.UmbralSimilitud}::real
                                     OR word_similarity(a.txt, normalizar_texto(COALESCE(r.nombre, ''))) >= {RepositorioCatalogoEfCore.UmbralSimilitud}::real
                                     OR EXISTS (
                                          SELECT 1
                                            FROM prestador_servicios ps
                                            JOIN servicios sv ON sv.id = ps.servicio_id
                                           WHERE ps.perfil_prestador_id = p.id
                                             AND ps.activo
                                             AND word_similarity(a.txt, normalizar_texto(sv.nombre)) >= {RepositorioCatalogoEfCore.UmbralSimilitud}::real)
                                   ))
                              )
                        )
                  )
            )
            SELECT id, slug, nombre_publico, descripcion, url_foto, rubro_nombre, zona_principal,
                   metros, tramo, tiene_verificada, promedio_calificacion, reputacion_orden,
                   total_resenas, precio_desde,
                   COUNT(*) OVER () AS total_filas
            FROM base
            -- Los filtros van aqui y no dentro de la base: asi COUNT(*) OVER () cuenta solo a quien los cumple.
            -- La nota minima se mira sobre la reputacion PUBLICA: quien tiene menos de 3 resenas vale -1 y
            -- no entra (RN-S5-11), igual que en la busqueda por rubro.
            WHERE ({c.SoloVerificados}::boolean = false OR tiene_verificada)
              AND ({c.CalificacionMinima}::numeric IS NULL OR reputacion_orden >= {c.CalificacionMinima}::numeric)
              -- El radio (RN-S3-04), tambien aqui fuera para que COUNT(*) OVER () cuente solo a
              -- quien entra. `metros` es nulo cuando no hay punto o el perfil no tiene ubicacion ni
              -- centro de zona: ese caso se EXCLUYE del radio a proposito, porque decir "a menos de
              -- 5 km" de alguien cuya distancia no se conoce seria mentir.
              AND ({c.RadioKm}::int IS NULL
                   OR (metros IS NOT NULL AND metros <= {c.RadioKm}::int * 1000))
            ORDER BY
                CASE WHEN {c.Orden}::text = 'cercania'    THEN tramo        END ASC  NULLS LAST,
                CASE WHEN {c.Orden}::text = 'precio_asc'  THEN precio_desde END ASC  NULLS LAST,
                CASE WHEN {c.Orden}::text = 'precio_desc' THEN precio_desde END DESC NULLS LAST,
                -- El resto es «recomendados», y tambien desempata a los demas: con sello primero,
                -- luego la reputacion publica, luego cuantas resenas, luego lo mas cerca.
                tiene_verificada DESC,
                reputacion_orden DESC,
                total_resenas DESC,
                tramo ASC NULLS LAST,
                id
            LIMIT {c.Limite} OFFSET {c.Desplazamiento}
            """).AsNoTracking().ToListAsync(ct);
    }

    public async Task<IReadOnlyList<FilaDeBusqueda>> PorZonaAsync(
        CriteriosDeConsulta c, PosicionDeBusqueda? desde, CancellationToken ct = default)
    {
        var hayCursor = desde is not null;
        var cVerificada = desde is { Verificada: true } ? 1 : 0;
        var cReputacion = desde?.Reputacion ?? -1m;
        var cResenas = desde?.Resenas ?? -1;
        var cId = desde?.Id ?? Guid.Empty;

        var hoy = Zass.Dominio.Comun.HoraDeChile.DiaLocal(c.Ahora);
        return await _ctx.Set<FilaDeBusqueda>().FromSqlInterpolated($"""
            WITH base AS (
                SELECT
                    p.id                                        AS id,
                    p.slug                                      AS slug,
                    p.nombre_publico                            AS nombre_publico,
                    p.descripcion                               AS descripcion,
                    p.url_foto                                  AS url_foto,
                    p.rubro_id                                  AS rubro_id,
                    etiqueta_de_zona(zp.nombre, zp.comuna, zp.tipo)       AS zona_principal,
                    p.promedio_calificacion                     AS promedio_calificacion,
                    CASE WHEN p.total_resenas >= 3
                         THEN COALESCE(p.promedio_calificacion, -1)
                         ELSE -1 END                            AS reputacion_orden,
                    p.total_resenas                             AS total_resenas,
                    EXISTS (
                        SELECT 1 FROM credenciales cr
                        WHERE cr.perfil_prestador_id = p.id
                          AND cr.estado = 'Verificada'
                          -- Sello vigente: Credencial.TieneSelloVigente (auditoría 22-nov-2026).
                          AND (cr.vence_en IS NULL OR cr.vence_en >= {hoy})
                    )                                           AS tiene_verificada,
                    NULL::double precision                      AS metros,
                    NULL::integer                               AS tramo
                FROM perfiles_prestador p
                JOIN suscripciones s
                     ON s.perfil_prestador_id = p.id
                    AND s.estado IN ('Prueba', 'Activa')
                    AND s.vigente_hasta > {c.Ahora}
                LEFT JOIN coberturas cpp
                     ON cpp.perfil_prestador_id = p.id AND cpp.es_principal
                LEFT JOIN zonas zp ON zp.id = cpp.zona_id
                WHERE p.estado = 'Publicado'
                  AND p.rubro_id = {c.RubroId}
                  AND EXISTS (
                        SELECT 1 FROM coberturas cz
                        WHERE cz.perfil_prestador_id = p.id
                          AND cz.zona_id IN (SELECT id FROM zonas_relacionadas({c.ZonaId}))
                  )
                  AND ({c.ServicioId}::int IS NULL OR EXISTS (
                        SELECT 1 FROM prestador_servicios ps
                        WHERE ps.perfil_prestador_id = p.id
                          AND ps.servicio_id = {c.ServicioId}
                          AND ps.activo
                  ))
            )
            SELECT * FROM base
            WHERE ({c.SoloVerificados} IS NOT TRUE OR tiene_verificada)
              AND ({c.CalificacionMinima}::numeric IS NULL
                   OR (total_resenas >= 3
                       AND promedio_calificacion >= {c.CalificacionMinima}))
              AND (NOT {hayCursor}
                   OR tiene_verificada::int < {cVerificada}
                   OR (tiene_verificada::int = {cVerificada} AND (
                         reputacion_orden < {cReputacion}
                      OR (reputacion_orden = {cReputacion} AND (
                            total_resenas < {cResenas}
                         OR (total_resenas = {cResenas} AND id > {cId}))))))
            ORDER BY tiene_verificada DESC, reputacion_orden DESC, total_resenas DESC, id
            LIMIT {c.Limite}
            """).AsNoTracking().ToListAsync(ct);
    }
}
