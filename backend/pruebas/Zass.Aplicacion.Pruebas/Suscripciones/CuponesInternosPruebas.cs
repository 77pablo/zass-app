using Zass.Aplicacion.Pruebas.Dobles;
using Zass.Aplicacion.Puertos;
using Zass.Aplicacion.Suscripciones;
using Zass.Dominio.Comun;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Pruebas.Suscripciones;

/// <summary>JQ-28. Administrar cupones desde el panel interno (API-89 a API-91).</summary>
public class CuponesInternosPruebas
{
    private static readonly Guid Admin = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000028");

    private readonly RelojFijo _reloj = new();
    private readonly CuponesEnMemoria _repo = new();
    private readonly AuditoriaEnMemoria _auditoria = new();
    private readonly List<string> _llamadas = new();
    private readonly ServicioCuponesInternos _servicio;

    public CuponesInternosPruebas() =>
        _servicio = new ServicioCuponesInternos(_repo, new UnidadQueAnota(_llamadas), _reloj, _auditoria);

    private CrearCuponCmd Cmd(int porcentaje = 20, string codigo = "VERANO20", DateTime? vence = null) =>
        new(codigo, porcentaje, vence ?? _reloj.Ahora.AddDays(30), null);

    [Theory]
    [InlineData(0)]
    [InlineData(101)]
    [InlineData(-1)]
    public async Task Un_porcentaje_fuera_de_1_a_100_es_invalido_y_no_guarda_nada(int porcentaje)
    {
        var r = await _servicio.CrearAsync(Cmd(porcentaje), Admin, null);

        Assert.False(r.Exito);
        Assert.Equal(Fallas.Validacion, r.Codigo);
        Assert.Empty(_repo.Filas);
        Assert.Empty(_auditoria.Registros);
        Assert.Empty(_llamadas);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public async Task Los_bordes_1_y_100_se_aceptan(int porcentaje)
    {
        var r = await _servicio.CrearAsync(Cmd(porcentaje), Admin, null);
        Assert.True(r.Exito);
        Assert.Equal(porcentaje, r.Valor!.Porcentaje);
    }

    [Fact]
    public async Task Sin_vencimiento_o_con_uno_pasado_es_invalido()
    {
        var sin = await _servicio.CrearAsync(new CrearCuponCmd("VERANO20", 20, null, null), Admin, null);
        var pasado = await _servicio.CrearAsync(Cmd(vence: _reloj.Ahora.AddMinutes(-1)), Admin, null);

        Assert.Equal(Fallas.Validacion, sin.Codigo);
        Assert.Equal(Fallas.Validacion, pasado.Codigo);
        Assert.Empty(_repo.Filas);
    }

    [Theory]
    [InlineData("AB")]
    [InlineData("CON ESPACIO")]
    [InlineData("AÑO2027")]
    [InlineData("")]
    public async Task Un_codigo_con_mala_forma_es_invalido(string codigo)
    {
        var r = await _servicio.CrearAsync(Cmd(codigo: codigo), Admin, null);
        Assert.Equal(Fallas.Validacion, r.Codigo);
    }

    [Fact]
    public async Task Crear_guarda_en_mayusculas_y_lo_anota_en_la_auditoria_con_quien()
    {
        var r = await _servicio.CrearAsync(Cmd(codigo: "  verano20 "), Admin, "203.0.113.7");

        Assert.True(r.Exito);
        var fila = Assert.Single(_repo.Filas);
        Assert.Equal("VERANO20", fila.Codigo);
        Assert.True(fila.Activo);
        var entrada = Assert.Single(_auditoria.Registros);
        Assert.Equal("crear_cupon", entrada.Accion);
        Assert.Equal("cupon", entrada.Entidad);
        Assert.Equal(Admin, entrada.ActorId);
        Assert.Contains("VERANO20", entrada.Contexto);
        Assert.Equal(new[] { "guardar" }, _llamadas);
    }

    [Fact]
    public async Task Un_codigo_repetido_es_conflicto()
    {
        await _servicio.CrearAsync(Cmd(), Admin, null);
        var r = await _servicio.CrearAsync(Cmd(codigo: "verano20"), Admin, null);

        Assert.Equal(Fallas.Conflicto, r.Codigo);
        Assert.Single(_repo.Filas);
    }

    [Fact]
    public async Task Desactivar_apaga_sin_borrar_y_deja_rastro_y_repetirlo_no_anota_de_nuevo()
    {
        await _servicio.CrearAsync(Cmd(), Admin, null);

        var r1 = await _servicio.CambiarActivoAsync("verano20", false, Admin, null);
        var r2 = await _servicio.CambiarActivoAsync("VERANO20", false, Admin, null);

        Assert.True(r1.Exito && r2.Exito);
        var fila = Assert.Single(_repo.Filas);
        Assert.False(fila.Activo);
        Assert.False(r1.Valor!.Vigente);
        Assert.Equal(new[] { "crear_cupon", "desactivar_cupon" }, _auditoria.Registros.Select(a => a.Accion));
    }

    [Fact]
    public async Task Cambiar_un_cupon_que_no_existe_es_no_encontrado()
    {
        var r = await _servicio.CambiarActivoAsync("NOEXISTE", true, Admin, null);
        Assert.Equal(Fallas.NoEncontrado, r.Codigo);
    }

    private sealed class CuponesEnMemoria : IRepositorioCupones
    {
        public List<Cupon> Filas { get; } = new();

        public Task<IReadOnlyList<Cupon>> ListarAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Cupon>>(Filas.ToList());

        public Task<Cupon?> PorCodigoAsync(string codigo, CancellationToken ct = default) =>
            Task.FromResult(Filas.FirstOrDefault(c => c.Codigo == codigo));

        public void Agregar(Cupon cupon) => Filas.Add(cupon);
    }
}
