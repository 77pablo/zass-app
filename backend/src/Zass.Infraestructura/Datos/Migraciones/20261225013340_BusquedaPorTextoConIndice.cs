using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zass.Infraestructura.Datos.Migraciones
{
    /// <summary>
    /// La barra de busqueda (API-63) deja de comparar el texto contra cada prestador del pais.
    /// Medido el 24-dic-2026 con 20.000 prestadores: 6,7 s antes, 0,1 s con esto.
    /// </summary>
    public partial class BusquedaPorTextoConIndice : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "CREATE INDEX ix_perfiles_prestador_nombre_trgm " +
                "ON perfiles_prestador USING gin (normalizar_texto(nombre_publico) gin_trgm_ops);");

            // El operador <% usa el indice, pero su umbral no es un argumento: es un ajuste de la
            // sesion (0,6 por omision). Se fija DENTRO de la funcion para no depender de la
            // conexion, que con un pooler se comparte. El 0.3 es
            // RepositorioCatalogoEfCore.UmbralSimilitud; CandadosBusquedaTolerante vigila que coincidan.
            migrationBuilder.Sql(@"
                CREATE FUNCTION perfiles_por_nombre(forma text, largo_minimo_fuzzy integer)
                RETURNS TABLE(id uuid)
                LANGUAGE sql STABLE
                SET pg_trgm.word_similarity_threshold = '0.3'
                AS $$
                    SELECT p.id FROM perfiles_prestador p
                     WHERE normalizar_texto(p.nombre_publico) LIKE '%' || forma || '%'
                    UNION
                    SELECT p.id FROM perfiles_prestador p
                     WHERE length(forma) >= largo_minimo_fuzzy
                       AND forma <% normalizar_texto(p.nombre_publico)
                $$;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP FUNCTION IF EXISTS perfiles_por_nombre(text, integer);");
            migrationBuilder.Sql("DROP INDEX IF EXISTS ix_perfiles_prestador_nombre_trgm;");
        }
    }
}
