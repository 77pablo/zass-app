using Zass.Aplicacion.Pruebas.Dobles;
using Zass.Aplicacion.Suscripciones;
using Zass.Aplicacion.Tarjetas;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Pruebas.Tarjetas;

/// <summary>
/// JQ-4: el tope MaxTarjetas del plan se respeta EN EL SERVIDOR al activar (API-55, CU-19).
/// El tope sale del servicio real de suscripciones, con planes en memoria: asi la prueba ve el
/// mismo criterio que la ficha (plan vigente; si no hay, el inicial).
/// </summary>
public class TopeDeTarjetasPruebas
{
    private static readonly DateTime Ahora = new(2026, 12, 11, 15, 0, 0, DateTimeKind.Utc);

    private readonly RepositorioTarjetasEnMemoria _repo = new();
    private readonly BaseEnMemoria _base = new();
    private readonly RelojFijo _reloj = new(Ahora);
    private readonly AuditoriaEnMemoria _auditor = new();
    private readonly ServicioTarjetas _servicio;
    private readonly PerfilPrestador _perfil = new() { Id = Guid.NewGuid(), Slug = "ana-gasfiter" };

    public TopeDeTarjetasPruebas()
    {
        // Tope 2 (no 1, el valor por omision): una constante equivocada no pasa.
        _base.Planes.Add(new Plan { Id = 1, Codigo = "prueba", Nombre = "Prueba", MaxTarjetas = 2, Activo = true });
        var suscripciones = new ServicioSuscripciones(
            new RepositorioSuscripcionesEnMemoria(_base), _base, _reloj, _auditor, new ColaEnMemoria());
        _servicio = new ServicioTarjetas(_repo, _base, _reloj, _auditor, new SecretosDeterministas(),
            new RepositorioAuditoriaEnMemoria(), new AlertasAdministradorEnMemoria(), suscripciones);
    }

    private void Activas(int cuantas, EstadoTarjeta estado = EstadoTarjeta.Activa)
    {
        for (var i = 0; i < cuantas; i++)
            _repo.Tarjetas.Add(new Tarjeta
            {
                UrlEstable = Tarjeta.GenerarUrlEstable(), Estado = estado,
                PerfilPrestadorId = _perfil.Id, ActivadaEn = Ahora.AddDays(-5),
            });
    }

    /// <summary>Emite una tarjeta nueva (sin dueno) y devuelve su segmento y su codigo en claro.</summary>
    private async Task<(Tarjeta Tarjeta, string Codigo)> UnaEmitidaAsync()
    {
        var emitida = (await _servicio.EmitirAsync()).Valor!;
        var tarjeta = _repo.Tarjetas.Single(t => t.UrlEstable == emitida.Segmento);
        // En memoria no hay navegacion: la ficha de destino se arma con el perfil.
        tarjeta.PerfilPrestador = _perfil;
        return (tarjeta, emitida.Codigo);
    }

    [Fact]
    public async Task Bajo_el_tope_activa()
    {
        Activas(1);
        var (tarjeta, codigo) = await UnaEmitidaAsync();

        var r = await _servicio.ActivarAsync(tarjeta.UrlEstable, codigo, _perfil.Id, null);

        Assert.True(r.Exito);
        Assert.Equal(EstadoTarjeta.Activa, tarjeta.Estado);
        Assert.Equal(_perfil.Id, tarjeta.PerfilPrestadorId);
    }

    [Fact]
    public async Task En_el_tope_rechaza_con_conflicto_y_no_gasta_el_codigo()
    {
        Activas(2);
        var (tarjeta, codigo) = await UnaEmitidaAsync();

        var r = await _servicio.ActivarAsync(tarjeta.UrlEstable, codigo, _perfil.Id, null);

        Assert.False(r.Exito);
        Assert.Equal(Fallas.Conflicto, r.Codigo);
        Assert.Equal(EstadoTarjeta.Emitida, tarjeta.Estado);
        Assert.Null(tarjeta.PerfilPrestadorId);
        Assert.NotNull(tarjeta.HashCodigoActivacion);
    }

    [Fact]
    public async Task Las_desactivadas_no_cuentan_para_el_tope()
    {
        Activas(1);
        Activas(3, EstadoTarjeta.Desactivada);
        var (tarjeta, codigo) = await UnaEmitidaAsync();

        var r = await _servicio.ActivarAsync(tarjeta.UrlEstable, codigo, _perfil.Id, null);

        Assert.True(r.Exito);
    }

    [Fact]
    public async Task En_el_tope_un_codigo_incorrecto_sigue_diciendo_codigo_no_valido()
    {
        // El 409 solo lo ve quien tiene el codigo correcto: lo demas responde como siempre (4B.3).
        Activas(2);
        var (tarjeta, _) = await UnaEmitidaAsync();

        var r = await _servicio.ActivarAsync(tarjeta.UrlEstable, "ABCD-EFGH-JKMN", _perfil.Id, null);

        Assert.Equal(Fallas.ReglaDeNegocio, r.Codigo);
        Assert.Equal("El código no es válido.", r.Mensaje);
    }

    [Fact]
    public async Task Con_suscripcion_vigente_manda_el_tope_de_su_plan()
    {
        _base.Planes.Add(new Plan { Id = 7, Codigo = "pro", Nombre = "Pro", MaxTarjetas = 4, Activo = true });
        _base.Suscripciones.Add(new Suscripcion
        {
            Id = Guid.NewGuid(), PerfilPrestadorId = _perfil.Id, PlanId = 7,
            Estado = EstadoSuscripcion.Activa, IniciaEn = Ahora.AddDays(-10), VigenteHasta = Ahora.AddDays(20),
        });
        Activas(3);
        var (tarjeta, codigo) = await UnaEmitidaAsync();

        var r = await _servicio.ActivarAsync(tarjeta.UrlEstable, codigo, _perfil.Id, null);

        Assert.True(r.Exito);
    }
}
