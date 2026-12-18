using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Zass.Infraestructura.Datos.Migraciones
{
    /// <summary>
    /// Auditoria 17-dic-2026, hallazgo 2: <c>usuarios.correo_canonico</c>, la bandeja a la que llega el
    /// correo (<c>Correos.Canonico</c>), unica. Impide crear una segunda cuenta con «pablo+x@gmail.com»
    /// o «p.ablo@gmail.com» teniendo ya «pablo@gmail.com».
    ///
    /// <para>
    /// Orden: la columna nace NULL; se rellena con el SQL que replica la regla de C#; si hay cuentas que
    /// llegan a la misma bandeja la migracion se detiene SIN dejar nada (EF Core 10 corre cada migracion
    /// en su transaccion y PostgreSQL deshace el ADD COLUMN); y solo entonces NOT NULL y el indice.
    /// El SQL vive en <see cref="SqlCorreoCanonico"/> para que las pruebas ejecuten el mismo texto.
    /// </para>
    /// </summary>
    public partial class CorreoCanonicoUnico : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "correo_canonico",
                table: "usuarios",
                type: "text",
                nullable: true);

            migrationBuilder.Sql(SqlCorreoCanonico.Relleno());

            migrationBuilder.Sql(SqlCorreoCanonico.ComprobarDuplicados());

            migrationBuilder.AlterColumn<string>(
                name: "correo_canonico",
                table: "usuarios",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "ux_usuarios_correo_canonico",
                table: "usuarios",
                column: "correo_canonico",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_usuarios_correo_canonico",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "correo_canonico",
                table: "usuarios");
        }
    }
}
