namespace Zass.Infraestructura.Datos.Migraciones;

/// <summary>
/// El SQL de la migracion CorreoCanonicoUnico (auditoria 17-dic-2026, hallazgo 2), aparte para que
/// las pruebas de integracion ejecuten EXACTAMENTE este texto (MigracionCorreoCanonicoPruebas) sobre
/// una tabla temporal. La tabla es parametro solo por eso; la migracion usa la de omision.
///
/// <para>
/// NO EDITAR una vez fusionada: es parte de una migracion ya aplicada. Si la regla de
/// <c>Correos.Canonico</c> cambia, va una migracion nueva que recalcule.
/// </para>
/// </summary>
internal static class SqlCorreoCanonico
{
    /// <summary>
    /// Rellena <c>correo_canonico</c> donde esta nulo, replicando <c>Correos.Canonico</c> paso a paso:
    /// <list type="number">
    /// <item><c>limpio</c>: minusculas y sin espacios en los extremos (Trim + ToLowerInvariant). Ojo: PostgreSQL no conoce el escape \v, por eso el
    /// tabulador vertical va como \x0B (un \v se leeria como la letra v y se comeria las v de los extremos).</item>
    /// <item><c>arroba</c>: posicion (desde 0) de la ULTIMA '@', como LastIndexOf; -1 si no hay.
    /// Si es &lt;= 0, el canonico es el correo limpio tal cual.</item>
    /// <item>El local se corta en el primer '+' solo si esta en posicion &gt; 0.</item>
    /// <item>En gmail.com y googlemail.com se quitan los puntos del local y el dominio queda gmail.com.</item>
    /// </list>
    /// Dos diferencias posibles con C#, que no alcanzan a los correos guardados por la aplicacion
    /// (ya vienen normalizados por ella): btrim quita solo los espacios ASCII listados, y lower()
    /// con locale C solo pliega ASCII.
    /// </summary>
    internal static string Relleno(string tabla = "usuarios") => $$"""
        UPDATE {{tabla}} AS t
           SET correo_canonico = CASE
                 WHEN p.arroba <= 0 THEN p.limpio
                 WHEN p.dominio IN ('gmail.com', 'googlemail.com')
                   THEN replace(p.local_sin_mas, '.', '') || '@gmail.com'
                 ELSE p.local_sin_mas || '@' || p.dominio
               END
          FROM (
                SELECT b.id, b.limpio, b.arroba,
                       substr(b.limpio, b.arroba + 2) AS dominio,
                       CASE WHEN position('+' IN b.local) > 1
                            THEN left(b.local, position('+' IN b.local) - 1)
                            ELSE b.local
                       END AS local_sin_mas
                  FROM (
                        SELECT a.id, a.limpio, a.arroba,
                               left(a.limpio, greatest(a.arroba, 0)) AS local
                          FROM (
                                SELECT x.id, x.limpio,
                                       CASE WHEN position('@' IN x.limpio) = 0 THEN -1
                                            ELSE length(x.limpio) - position('@' IN reverse(x.limpio))
                                       END AS arroba
                                  FROM (
                                        SELECT id, lower(btrim(correo::text, E' \t\n\r\f\x0B')) AS limpio
                                          FROM {{tabla}}
                                         WHERE correo_canonico IS NULL
                                       ) x
                               ) a
                       ) b
               ) p
         WHERE t.id = p.id;
        """;

    /// <summary>
    /// Antes de crear el indice unico: si hay cuentas que llegan a la misma bandeja, la migracion se
    /// detiene con un mensaje que dice CUANTAS (todas las de los grupos repetidos) y donde mirar, sin
    /// ningun correo: quedaria en el registro del despliegue. Corre dentro de la transaccion de la
    /// migracion (EF Core 10 envuelve cada migracion en la suya y PostgreSQL deshace el DDL), asi que
    /// el RAISE deshace tambien la columna recien agregada.
    /// </summary>
    internal static string ComprobarDuplicados(string tabla = "usuarios") => $$"""
        DO $$
        DECLARE n bigint;
        BEGIN
            SELECT coalesce(sum(g.cuantas), 0) INTO n
              FROM (SELECT count(*) AS cuantas
                      FROM {{tabla}}
                     GROUP BY correo_canonico
                    HAVING count(*) > 1) g;
            IF n > 0 THEN
                RAISE EXCEPTION 'correo_canonico: hay % cuentas que llegan a la misma bandeja; resolverlas antes de migrar (ver ESTADO.md)', n;
            END IF;
        END
        $$;
        """;
}
