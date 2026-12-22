using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Migrations.Operations;
using Zass.Aplicacion.Catalogo;
using Zass.Aplicacion.Comun;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Identidad;
using Zass.Infraestructura.Datos.Repositorios;
using Zass.Infraestructura.Seguridad;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// El catalogo completo del PR #257 (36 rubros, ids 6-41, y 263 servicios, ids 601-4104)
/// contra PostgreSQL de verdad.
///
/// La migracion de ese PR (<c>20261204160000_CatalogoCompleto</c>) no tenia
/// <c>[DbContext]</c> ni <c>[Migration]</c>: EF nunca la descubrio y nunca se aplico, ni en el
/// CI ni en ningun otro lado, y nada lo noto porque las pruebas seguian esperando 5 rubros.
/// Estas pruebas leen la base que dejan las migraciones, asi que si el catalogo vuelve a
/// quedar fuera de la cadena de EF, caen.
///
/// Los numeros van escritos a mano a proposito: derivarlos de la migracion haria que la
/// prueba vigilara a la migracion con la propia migracion.
/// </summary>
public class CatalogoCompletoIntegracionPruebas : IDisposable
{
    private readonly ContextoDePrueba _prueba = new();
    private readonly RepositorioCatalogoEfCore _repo;
    private readonly ServicioCatalogo _servicio;

    /// <summary>El nombre con que se busca la migracion entre las que EF conoce.</summary>
    private const string SufijoDeLaMigracion = "_CatalogoCompletoAplicado";

    private const short Corretaje = 1;
    private const short Electricidad = 6;
    private const short Topografia = 41;
    private const short Oficios = 5;

    public CatalogoCompletoIntegracionPruebas()
    {
        var ctx = _prueba.Ctx;
        _repo = new RepositorioCatalogoEfCore(ctx);
        _servicio = new ServicioCatalogo(
            _repo, new UnidadDeTrabajoEfCore(ctx), new RelojUtc(), new AuditorEfCore(ctx));
    }

    public void Dispose() => _prueba.Dispose();

    // ------------------------------------------------------------- lo sembrado

    /// <summary>
    /// 5 de CatalogoSembrado + 36 del catalogo completo, menos «Técnicos y oficios» (5), que
    /// queda inactivo: sus servicios pasaron a su rubro propio y en una base nueva nadie lo usa.
    /// </summary>
    [Fact]
    public async Task Hay_40_rubros_activos_con_electricidad_y_gasfiteria()
    {
        var rubros = await _repo.RubrosActivosAsync(null, 50);

        Assert.Equal(40, rubros.Count);
        Assert.Contains(rubros, r => r.Id == 6 && r.Codigo == "electricidad" && r.Nombre == "Electricidad");
        Assert.Contains(rubros, r => r.Id == 7 && r.Codigo == "gasfiteria" && r.Nombre == "Gasfitería");
        Assert.Contains(rubros, r => r.Id == 41 && r.Codigo == "topografia");
        // Los 5 de antes siguen ahi.
        Assert.Contains(rubros, r => r.Id == 1 && r.Codigo == "corretaje");
        Assert.DoesNotContain(rubros, r => r.Id == Oficios);
    }

    /// <summary>
    /// Se cuentan por rango de id y no la tabla entera: otras pruebas agregan servicios
    /// propios (es_catalogo = false), y esos no son del catalogo.
    /// </summary>
    [Fact]
    public async Task Hay_261_servicios_de_catalogo_entre_601_y_4104()
    {
        var cuantos = await _prueba.Ctx.Servicios
            .CountAsync(s => s.EsCatalogo && s.Id >= 601 && s.Id <= 4104);

        // 263 del #257 menos el 801 «Pintura de interiores» (= 504) y el 1301 «Instalación de
        // aire acondicionado» (= 508): los dos ya existian como oficio base, movido a su rubro.
        Assert.Equal(261, cuantos);
    }

    /// <summary>
    /// El #257 lo traia como «soldadura mig tig y arco»: sin las comas, que ClaveDeNombre
    /// no quita. Con esa clave, quien escribiera el nombre tal cual no encontraba el del
    /// catalogo y creaba un servicio propio duplicado al lado.
    /// </summary>
    [Fact]
    public async Task El_servicio_1406_tiene_la_clave_con_comas()
    {
        var soldadura = await _prueba.Ctx.Servicios.SingleOrDefaultAsync(s => s.Id == 1406);

        Assert.NotNull(soldadura);
        Assert.Equal("Soldadura MIG, TIG y arco", soldadura!.Nombre);
        Assert.Equal("soldadura mig, tig y arco", soldadura.NombreNormalizado);
        Assert.Equal((short)14, soldadura.RubroId);
        Assert.True(soldadura.EsCatalogo);
    }

    /// <summary>
    /// La clave la calcula SIEMPRE Texto.ClaveDeNombre, en C#. Si la siembra trae otra, la
    /// busqueda por nombre (ServicioPorNombreAsync) no encuentra el del catalogo y el
    /// prestador termina creando un duplicado.
    /// </summary>
    [Fact]
    public async Task Todo_servicio_de_catalogo_tiene_la_clave_de_ClaveDeNombre()
    {
        var catalogo = await _prueba.Ctx.Servicios.Where(s => s.EsCatalogo).ToListAsync();

        Assert.True(catalogo.Count >= 300, $"solo hay {catalogo.Count} servicios de catalogo");
        var malos = catalogo
            .Where(s => s.NombreNormalizado != Texto.ClaveDeNombre(s.Nombre))
            .Select(s => $"{s.Id} «{s.NombreNormalizado}» en vez de «{Texto.ClaveDeNombre(s.Nombre)}»")
            .ToList();
        Assert.Empty(malos);
    }

    /// <summary>Y por eso, escrito a mano, se reutiliza el del catalogo.</summary>
    [Fact]
    public async Task Soldadura_escrita_a_mano_encuentra_el_1406()
    {
        var encontrado = await _repo.ServicioPorNombreAsync(
            14, Texto.ClaveDeNombre("SOLDADURA MIG, TIG Y ARCO"));

        Assert.NotNull(encontrado);
        Assert.Equal(1406, encontrado!.Id);
    }

    // ------------------------------------------------------------ la secuencia

    /// <summary>
    /// `servicios.id` es identity y el catalogo entra con ids explicitos, que no mueven la
    /// secuencia. CatalogoSembrado la dejo en 1000, y el catalogo completo usa ids hasta el
    /// 4104 (1001-1007, 1101-1107...): sin moverla, el servicio propio que escribe un
    /// prestador por API-20 chocaria con la clave primaria de uno sembrado.
    /// </summary>
    [Fact]
    public async Task Un_servicio_propio_nuevo_recibe_un_id_mayor_que_el_catalogo()
    {
        Assert.True(await _prueba.Ctx.Servicios.AnyAsync(s => s.Id == 4104),
            "el servicio 4104 del catalogo no esta");
        var perfil = await UnPrestadorAsync(Corretaje);

        var r = await _servicio.ReemplazarServiciosAsync(new ReemplazarServiciosCmd(
            perfil.Id, Corretaje, MaxServicios: 10, new[]
            {
                new ServicioOfrecidoCmd(null, $"Servicio propio {Guid.NewGuid():N}", 60, "manual", null),
            }));

        Assert.True(r.Exito, r.Mensaje);
        var creado = await _prueba.Ctx.Servicios
            .Where(s => !s.EsCatalogo && s.RubroId == Corretaje)
            .OrderByDescending(s => s.Id)
            .FirstAsync();
        Assert.True(creado.Id > 4104, $"el identificador fue {creado.Id}");
    }

    // ------------------------------------------------- la migracion, otra vez

    /// <summary>
    /// El Up es SQL idempotente: si el catalogo ya estaba (entero o en parte, p. ej. porque
    /// alguien lo cargo a mano), aplicarlo no falla ni duplica. Se ejecuta el SQL de la
    /// migracion de verdad, leido de EF, dos veces mas sobre una base que ya lo tiene, dentro
    /// de la transaccion de la prueba.
    /// </summary>
    [Fact]
    public async Task Aplicar_el_Up_otra_vez_no_falla_ni_duplica()
    {
        var sentencias = SqlDeLaMigracion(m => m.UpOperations);
        var rubrosAntes = await _prueba.Ctx.Rubros.CountAsync();
        var serviciosAntes = await _prueba.Ctx.Servicios.CountAsync();

        foreach (var _ in Enumerable.Range(0, 2))
            foreach (var sql in sentencias)
                await _prueba.Ctx.Database.ExecuteSqlRawAsync(sql);

        Assert.Equal(rubrosAntes, await _prueba.Ctx.Rubros.CountAsync());
        Assert.Equal(serviciosAntes, await _prueba.Ctx.Servicios.CountAsync());
        Assert.Equal("soldadura mig, tig y arco", await _prueba.Ctx.Servicios
            .Where(s => s.Id == 1406).Select(s => s.NombreNormalizado).SingleAsync());
    }

    /// <summary>
    /// El caso de produccion: los servicios propios de los prestadores reciben ids desde 1000
    /// (CatalogoSembrado) y el catalogo usa 1001-1007, 1101-1107... Si un propio ya ocupa el
    /// id de uno del catalogo, ese servicio del catalogo no puede saltarse en silencio: entra
    /// con otro id, y el propio queda intacto. Una ejecucion mas no lo duplica.
    /// </summary>
    [Fact]
    public async Task Un_id_del_catalogo_ocupado_por_un_servicio_propio_no_se_pierde()
    {
        var sentencias = SqlDeLaMigracion(m => m.UpOperations);
        // 1001 es «Radieres y losas», de Albañileria (10). En la base de pruebas nadie lo ofrece.
        Assert.False(await _prueba.Ctx.PrestadorServicios.AnyAsync(o => o.ServicioId == 1001));
        await _prueba.Ctx.Database.ExecuteSqlRawAsync("DELETE FROM servicios WHERE id = 1001");
        await _prueba.Ctx.Database.ExecuteSqlRawAsync(
            "INSERT INTO servicios (id, descripcion, es_catalogo, nombre, nombre_normalizado, rubro_id) "
            + "VALUES (1001, NULL, false, 'Cambio de chapa a domicilio', 'cambio de chapa a domicilio', 16)");

        foreach (var sql in sentencias)
            await _prueba.Ctx.Database.ExecuteSqlRawAsync(sql);

        _prueba.Ctx.ChangeTracker.Clear();
        var delCatalogo = await _prueba.Ctx.Servicios.AsNoTracking()
            .SingleOrDefaultAsync(s => s.RubroId == 10 && s.NombreNormalizado == "radieres y losas");
        Assert.NotNull(delCatalogo);
        Assert.Equal("Radieres y losas", delCatalogo!.Nombre);
        Assert.True(delCatalogo.EsCatalogo);
        Assert.NotEqual(1001, delCatalogo.Id);
        Assert.True(delCatalogo.Id > 4104, $"el renumerado recibio {delCatalogo.Id}");

        var propio = await _prueba.Ctx.Servicios.AsNoTracking().SingleAsync(s => s.Id == 1001);
        Assert.Equal("Cambio de chapa a domicilio", propio.Nombre);
        Assert.Equal("cambio de chapa a domicilio", propio.NombreNormalizado);
        Assert.Equal((short)16, propio.RubroId);
        Assert.False(propio.EsCatalogo);

        // Tercera ejecucion (la primera fue la de Migrate): ni duplica ni renumera otra vez.
        var antes = await _prueba.Ctx.Servicios.CountAsync();
        foreach (var sql in sentencias)
            await _prueba.Ctx.Database.ExecuteSqlRawAsync(sql);

        Assert.Equal(antes, await _prueba.Ctx.Servicios.CountAsync());
        Assert.Equal(1, await _prueba.Ctx.Servicios
            .CountAsync(s => s.RubroId == 10 && s.NombreNormalizado == "radieres y losas"));
        Assert.Equal(delCatalogo.Id, await _prueba.Ctx.Servicios
            .Where(s => s.RubroId == 10 && s.NombreNormalizado == "radieres y losas")
            .Select(s => s.Id).SingleAsync());
    }

    /// <summary>
    /// El Down borra solo lo que la migracion sembro y nadie usa. Un servicio que un
    /// prestador ofrece, y el rubro de un perfil, se quedan: borrarlos arrastraria la oferta
    /// (y con ella bloques y citas) por la cascada.
    /// </summary>
    [Fact]
    public async Task El_Down_no_borra_lo_que_esta_en_uso()
    {
        var perfil = await UnPrestadorAsync(Electricidad);
        _prueba.Ctx.PrestadorServicios.Add(new PrestadorServicio
        {
            PerfilPrestadorId = perfil.Id, ServicioId = 601, DuracionMinutos = 60,
        });
        await _prueba.Ctx.SaveChangesAsync();
        var sentencias = SqlDeLaMigracion(m => m.DownOperations);

        foreach (var sql in sentencias)
            await _prueba.Ctx.Database.ExecuteSqlRawAsync(sql);

        _prueba.Ctx.ChangeTracker.Clear();
        // Lo que esta en uso, se queda.
        Assert.True(await _prueba.Ctx.Servicios.AnyAsync(s => s.Id == 601));
        Assert.True(await _prueba.Ctx.Rubros.AnyAsync(r => r.Id == Electricidad));
        // Lo que no, se va.
        Assert.False(await _prueba.Ctx.Servicios.AnyAsync(s => s.Id == 602));
        Assert.False(await _prueba.Ctx.Servicios.AnyAsync(s => s.Id == 4104));
        Assert.False(await _prueba.Ctx.Rubros.AnyAsync(r => r.Id == Topografia));
        // Lo de CatalogoSembrado no es de esta migracion.
        Assert.True(await _prueba.Ctx.Servicios.AnyAsync(s => s.Id == 101));
        Assert.True(await _prueba.Ctx.Rubros.AnyAsync(r => r.Id == Corretaje));
    }

    // ------------------------------------------------------------- «Técnicos y oficios»

    /// <summary>
    /// Los 10 servicios del rubro general «Técnicos y oficios» pasan a su rubro propio
    /// (decision de Pablo, 17-dic, opcion B). Se mueven CON su id: las ofertas de los
    /// prestadores (prestador_servicios) los siguen solas. Destinos escritos a mano.
    /// </summary>
    [Theory]
    [InlineData(501, 6)]    // Instalación eléctrica -> Electricidad
    [InlineData(502, 7)]    // Reparación de gasfitería -> Gasfitería
    [InlineData(503, 7)]    // Instalación de calefón -> Gasfitería
    [InlineData(504, 8)]    // Pintura de interiores -> Pintura y revestimientos
    [InlineData(505, 12)]   // Cerámica y piso flotante -> Pisos y revestimientos
    [InlineData(506, 11)]   // Reparación de techumbre -> Techumbre
    [InlineData(507, 16)]   // Cerrajería -> Cerrajería y seguridad
    [InlineData(508, 13)]   // Aire acondicionado -> Climatización
    [InlineData(509, 14)]   // Soldadura y estructuras metálicas -> Soldadura
    [InlineData(510, 13)]   // Estufas y calefacción -> Climatización
    public async Task Cada_servicio_de_oficios_pasa_a_su_rubro_con_su_id(int id, short rubro)
    {
        var servicio = await _prueba.Ctx.Servicios.AsNoTracking().SingleAsync(s => s.Id == id);

        Assert.Equal(rubro, servicio.RubroId);
        Assert.True(servicio.EsCatalogo);
    }

    [Fact]
    public async Task Pintura_de_interiores_queda_una_sola_vez_en_Pintura()
    {
        var pinturas = await _prueba.Ctx.Servicios.AsNoTracking()
            .Where(s => s.EsCatalogo && s.NombreNormalizado == "pintura de interiores")
            .ToListAsync();

        var unica = Assert.Single(pinturas);
        Assert.Equal(504, unica.Id);
        Assert.Equal((short)8, unica.RubroId);
        Assert.False(await _prueba.Ctx.Servicios.AnyAsync(s => s.Id == 801));
    }

    [Fact]
    public async Task Oficios_sin_uso_queda_inactivo_y_no_se_ofrece()
    {
        var oficios = await _prueba.Ctx.Rubros.AsNoTracking().SingleAsync(r => r.Id == Oficios);

        Assert.False(oficios.Activo);
        Assert.False(await _servicio.ExisteRubroActivoAsync(Oficios));
    }

    /// <summary>
    /// En produccion puede haber perfiles con rubro 5: si se desactivara, esos prestadores
    /// desaparecerian de la busqueda (ServicioBusqueda exige rubro activo). Entonces se queda.
    /// </summary>
    [Fact]
    public async Task Con_un_perfil_en_oficios_el_rubro_sigue_activo()
    {
        await _prueba.Ctx.Database.ExecuteSqlRawAsync("UPDATE rubros SET activo = true WHERE id = 5");
        await UnPrestadorAsync(Oficios);

        foreach (var sql in SqlDeLaMigracion(m => m.UpOperations))
            await _prueba.Ctx.Database.ExecuteSqlRawAsync(sql);

        _prueba.Ctx.ChangeTracker.Clear();
        Assert.True(await _prueba.Ctx.Rubros.Where(r => r.Id == Oficios).Select(r => r.Activo).SingleAsync());
    }

    /// <summary>Lo mismo si un prestador tiene un servicio propio en ese rubro.</summary>
    [Fact]
    public async Task Con_un_servicio_propio_en_oficios_el_rubro_sigue_activo()
    {
        await _prueba.Ctx.Database.ExecuteSqlRawAsync("UPDATE rubros SET activo = true WHERE id = 5");
        await _prueba.Ctx.Database.ExecuteSqlRawAsync(
            "INSERT INTO servicios (descripcion, es_catalogo, nombre, nombre_normalizado, rubro_id) "
            + "VALUES (NULL, false, 'Armado de muebles', 'armado de muebles', 5)");

        foreach (var sql in SqlDeLaMigracion(m => m.UpOperations))
            await _prueba.Ctx.Database.ExecuteSqlRawAsync(sql);

        _prueba.Ctx.ChangeTracker.Clear();
        Assert.True(await _prueba.Ctx.Rubros.Where(r => r.Id == Oficios).Select(r => r.Activo).SingleAsync());
    }

    /// <summary>El Down devuelve los 10 servicios a «Técnicos y oficios» y lo reactiva.</summary>
    [Fact]
    public async Task El_Down_devuelve_los_oficios_a_su_rubro()
    {
        foreach (var sql in SqlDeLaMigracion(m => m.DownOperations))
            await _prueba.Ctx.Database.ExecuteSqlRawAsync(sql);

        _prueba.Ctx.ChangeTracker.Clear();
        var rubros = await _prueba.Ctx.Servicios
            .Where(s => s.Id >= 501 && s.Id <= 510).Select(s => s.RubroId).ToListAsync();
        Assert.Equal(10, rubros.Count);
        Assert.All(rubros, r => Assert.Equal(Oficios, r));
        Assert.True(await _prueba.Ctx.Rubros.Where(r => r.Id == Oficios).Select(r => r.Activo).SingleAsync());
    }

    // ------------------------------------------------------------- ayudas

    /// <summary>
    /// Las sentencias de la migracion tal como EF las conoce. Si EF no la descubre (le falta
    /// [Migration], como al huerfano del #257), esto falla con un mensaje claro en vez de
    /// pasar en silencio.
    /// </summary>
    private List<string> SqlDeLaMigracion(Func<Migration, IReadOnlyList<MigrationOperation>> operaciones)
    {
        var ensamblado = _prueba.Ctx.GetService<IMigrationsAssembly>();
        var id = ensamblado.Migrations.Keys.SingleOrDefault(k => k.EndsWith(SufijoDeLaMigracion, StringComparison.Ordinal));
        Assert.True(id is not null, $"EF no conoce ninguna migracion *{SufijoDeLaMigracion}");

        var migracion = ensamblado.CreateMigration(
            ensamblado.Migrations[id!], _prueba.Ctx.Database.ProviderName!);
        var ops = operaciones(migracion);

        // Todo es SQL escrito a mano: el modelo no cambia con esta migracion.
        Assert.NotEmpty(ops);
        Assert.All(ops, o => Assert.IsType<SqlOperation>(o));
        return ops.Cast<SqlOperation>().Select(o => o.Sql).ToList();
    }

    private async Task<PerfilPrestador> UnPrestadorAsync(short rubroId)
    {
        var usuario = new Usuario
        {
            Correo = $"catcomp-{Guid.NewGuid():N}@zass.local",
            HashContrasena = "x",
            Nombre = "Prestador de prueba",
            CorreoVerificado = true,
        };
        _prueba.Ctx.Usuarios.Add(usuario);

        var perfil = new PerfilPrestador
        {
            UsuarioId = usuario.Id,
            NombrePublico = $"Estudio {Guid.NewGuid():N}",
            Slug = $"catcomp-{Guid.NewGuid():N}",
            RubroId = rubroId,
        };
        _prueba.Ctx.PerfilesPrestador.Add(perfil);
        await _prueba.Ctx.SaveChangesAsync();
        return perfil;
    }
}
