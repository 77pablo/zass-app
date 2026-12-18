using Microsoft.EntityFrameworkCore;
using Npgsql;
using Zass.Aplicacion.Comun;
using Zass.Dominio.Identidad;
using Zass.Infraestructura.Datos.Migraciones;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// Auditoria 17-dic-2026, hallazgo 2 (parte con migracion): <c>usuarios.correo_canonico</c>, leida
/// EN LA BASE con las migraciones aplicadas.
///
/// <para>
/// Lo que se vigila: que la columna sea obligatoria y el indice unico exista y rechace dos cuentas
/// con la misma bandeja; que el SQL que rellena las filas viejas de la migracion de lo MISMO que
/// <see cref="Texto.CorreoCanonico"/> (si no, el indice dejaria pasar duplicados que la aplicacion
/// si ve, o al reves); y que la comprobacion de duplicados detenga la migracion con un mensaje sin
/// datos personales.
/// </para>
///
/// <para>
/// El relleno y la comprobacion se ejecutan con el SQL REAL de la migracion
/// (<see cref="SqlCorreoCanonico"/>), sobre una tabla temporal de la sesion: <c>usuarios</c> ya tiene
/// la columna obligatoria y el indice, asi que ahi no se pueden sembrar filas sin canonico ni
/// duplicados, y alterarla en una base compartida bloquearia a las demas pruebas.
/// </para>
/// </summary>
public class MigracionCorreoCanonicoPruebas
{
    private static async Task<NpgsqlConnection> AbrirAsync()
    {
        var cn = new NpgsqlConnection(Conexion.Cadena);
        await cn.OpenAsync();
        return cn;
    }

    private static async Task EjecutarAsync(NpgsqlConnection cn, string sql)
    {
        await using var cmd = new NpgsqlCommand(sql, cn);
        await cmd.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task La_columna_es_texto_obligatorio()
    {
        await using var cn = await AbrirAsync();
        await using var cmd = new NpgsqlCommand(
            """
            SELECT data_type || '|' || is_nullable
            FROM information_schema.columns
            WHERE table_name = 'usuarios' AND column_name = 'correo_canonico'
            """, cn);

        Assert.Equal("text|NO", await cmd.ExecuteScalarAsync() as string);
    }

    /// <summary>
    /// El indice unico, por nombre y definicion. Sin filtro a proposito: el de <c>correo</c> tampoco
    /// lo tiene, porque la baja reescribe el correo (y con el, el canonico) en vez de dejarlo.
    /// </summary>
    [Fact]
    public async Task El_indice_unico_existe_sobre_correo_canonico_y_sin_filtro()
    {
        await using var cn = await AbrirAsync();
        await using var cmd = new NpgsqlCommand(
            "SELECT indexdef FROM pg_indexes WHERE tablename = 'usuarios' AND indexname = @n", cn);
        cmd.Parameters.AddWithValue("n", "ux_usuarios_correo_canonico");

        var definicion = await cmd.ExecuteScalarAsync() as string;

        Assert.NotNull(definicion);
        Assert.Contains("CREATE UNIQUE INDEX", definicion);
        Assert.EndsWith("(correo_canonico)", definicion);
        Assert.DoesNotContain("WHERE", definicion);
    }

    /// <summary>
    /// La garantia de verdad ante dos registros simultaneos: la base no acepta una segunda cuenta
    /// con la misma bandeja aunque el correo escrito sea distinto. Dentro de una transaccion que se
    /// deshace: no deja filas.
    /// </summary>
    [Fact]
    public async Task La_base_rechaza_dos_cuentas_que_llegan_a_la_misma_bandeja()
    {
        using var prueba = new ContextoDePrueba();
        var marca = Guid.NewGuid().ToString("N");
        prueba.Ctx.Usuarios.Add(new Usuario { Correo = $"canon{marca}@gmail.com", Nombre = "Una" });
        await prueba.Ctx.SaveChangesAsync();

        prueba.Ctx.Usuarios.Add(new Usuario { Correo = $"ca.non{marca}+otra@googlemail.com", Nombre = "Otra" });
        var error = await Assert.ThrowsAsync<DbUpdateException>(() => prueba.Ctx.SaveChangesAsync());

        var pg = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal(PostgresErrorCodes.UniqueViolation, pg.SqlState);
        Assert.Equal("ux_usuarios_correo_canonico", pg.ConstraintName);
    }

    /// <summary>
    /// Casos borde del relleno, con el valor esperado escrito a mano (no derivado de C#) Y comparado
    /// ademas con <see cref="Texto.CorreoCanonico"/>: el literal vigila el SQL y el C# a la vez.
    /// </summary>
    public static TheoryData<string, string> Casos => new()
    {
        { "  Pablo.Perez@Correo.CL  ", "pablo.perez@correo.cl" },   // mayusculas y espacios
        { "+zass@gmail.com", "+zass@gmail.com" },                   // '+' en la posicion 0: no se corta
        { "pablo+@gmail.com", "pablo@gmail.com" },                  // '+' al final del local
        { "sin-arroba.cl", "sin-arroba.cl" },                       // sin '@': el correo limpio tal cual
        { "@gmail.com", "@gmail.com" },                             // '@' en la posicion 0: tal cual
        { "P.Ablo+Algo@GoogleMail.com", "pablo@gmail.com" },        // googlemail, puntos y '+'
        { "a.b+c.d@gmail.com", "ab@gmail.com" },                    // el '+' corta antes de quitar puntos
        { "pablo.e@empresa.cl", "pablo.e@empresa.cl" },             // fuera de Gmail el punto se queda
        { "ana+ventas@empresa.cl", "ana@empresa.cl" },              // '+' en otro dominio
        { "pablo@gmail.com.ar", "pablo@gmail.com.ar" },             // no es Gmail
        { "a.b@c@gmail.com", "ab@c@gmail.com" },                    // manda la ULTIMA '@', como LastIndexOf
        { "victor@dominio.tv", "victor@dominio.tv" },               // las letras de los extremos no son espacio
        { "\tana@x.cl\n", "ana@x.cl" },                            // tabulador y salto de linea, como Trim
    };

    [Theory]
    [MemberData(nameof(Casos))]
    public async Task El_relleno_de_la_migracion_da_lo_mismo_que_CorreoCanonico(string correo, string esperado)
    {
        Assert.Equal(esperado, Texto.CorreoCanonico(correo));

        await using var cn = await AbrirAsync();
        await EjecutarAsync(cn,
            "CREATE TEMP TABLE prueba_canonico (id serial PRIMARY KEY, correo citext NOT NULL, correo_canonico text)");
        await using (var insertar = new NpgsqlCommand(
            "INSERT INTO prueba_canonico (correo) VALUES (@c)", cn))
        {
            insertar.Parameters.AddWithValue("c", correo);
            await insertar.ExecuteNonQueryAsync();
        }

        await EjecutarAsync(cn, SqlCorreoCanonico.Relleno("prueba_canonico"));

        await using var leer = new NpgsqlCommand("SELECT correo_canonico FROM prueba_canonico", cn);
        Assert.Equal(esperado, await leer.ExecuteScalarAsync() as string);
    }

    private static async Task<NpgsqlConnection> TablaConCanonicosAsync(params string[] canonicos)
    {
        var cn = await AbrirAsync();
        await EjecutarAsync(cn, "CREATE TEMP TABLE prueba_duplicados (id serial PRIMARY KEY, correo_canonico text)");
        foreach (var c in canonicos)
        {
            await using var cmd = new NpgsqlCommand("INSERT INTO prueba_duplicados (correo_canonico) VALUES (@c)", cn);
            cmd.Parameters.AddWithValue("c", c);
            await cmd.ExecuteNonQueryAsync();
        }
        return cn;
    }

    /// <summary>
    /// Con duplicados la migracion se detiene: el mensaje dice cuantas cuentas chocan y donde mirar,
    /// y NO lleva ningun correo (es un dato personal y quedaria en el registro del despliegue).
    /// </summary>
    [Fact]
    public async Task Con_duplicados_la_comprobacion_falla_con_un_mensaje_sin_correos()
    {
        await using var cn = await TablaConCanonicosAsync(
            "pablo@gmail.com", "pablo@gmail.com", "ana@empresa.cl", "ana@empresa.cl", "ana@empresa.cl", "sola@x.cl");

        var error = await Assert.ThrowsAsync<PostgresException>(
            () => EjecutarAsync(cn, SqlCorreoCanonico.ComprobarDuplicados("prueba_duplicados")));

        Assert.Equal(PostgresErrorCodes.RaiseException, error.SqlState);
        Assert.Equal(
            "correo_canonico: hay 5 cuentas que llegan a la misma bandeja; resolverlas antes de migrar (ver ESTADO.md)",
            error.MessageText);
        Assert.DoesNotContain("@", error.MessageText);
    }

    [Fact]
    public async Task Sin_duplicados_la_comprobacion_no_dice_nada()
    {
        await using var cn = await TablaConCanonicosAsync("pablo@gmail.com", "ana@empresa.cl");

        await EjecutarAsync(cn, SqlCorreoCanonico.ComprobarDuplicados("prueba_duplicados"));
    }
}
