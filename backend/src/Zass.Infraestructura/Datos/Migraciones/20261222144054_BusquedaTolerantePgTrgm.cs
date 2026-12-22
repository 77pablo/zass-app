using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zass.Infraestructura.Datos.Migraciones
{
    /// <inheritdoc />
    public partial class BusquedaTolerantePgTrgm : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // La busqueda del catalogo (API-88 y API-02) pasa a tolerar ERRATAS con trigramas:
            // "tasacion comercila" encuentra "Tasación comercial". pg_trgm compara el parecido de
            // deletreo, y se aplica ENCIMA del texto que ya normaliza Texto.ClaveDeNombre /
            // normalizar_texto() (plegado de tildes y minusculas). No se usa unaccent, por la misma
            // razon del #305 (no esta garantizada en el servidor); solo pg_trgm, que SI se verifico
            // presente en los tres entornos antes de crear esta migracion: portatil local 16.4
            // (herramientas\pgsql\lib\pg_trgm.dll), CI (postgis/postgis:17-3.5) y Neon (soportada).
            migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");

            // Indice GIN de trigramas sobre la columna que ya busca el catalogo. Acelera tanto el
            // LIKE '%...%' de siempre como el operador de similitud (word_similarity). Es aditivo e
            // independiente de los indices GiST de PostGIS sobre geography: no cambia los planes de
            // la busqueda geografica. El catalogo son cientos de filas y cambia rara vez, asi que la
            // amplificacion de escritura es despreciable.
            migrationBuilder.Sql(
                "CREATE INDEX ix_servicios_nombre_normalizado_trgm " +
                "ON servicios USING gin (nombre_normalizado gin_trgm_ops);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_servicios_nombre_normalizado_trgm;");

            // La extension NO se elimina a proposito: quitarla con DROP EXTENSION arrastraria
            // cualquier indice u objeto que dependa de ella, y es un recurso del esquema, no de
            // esta tabla. Dejarla instalada no tiene costo.
        }
    }
}
