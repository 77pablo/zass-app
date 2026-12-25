using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Zass.Aplicacion.Puertos;
using Zass.Infraestructura.Fondo;

namespace Zass.Infraestructura.Push;

/// <summary>
/// ES-3. El trabajo de fondo que despacha los push encolados. Sin claves VAPID termina al
/// arrancar (las filas de push no se crean igual si nadie registro un navegador, y las que
/// haya caducan solas). Seguro con varias replicas: la reserva la hace PostgreSQL.
/// </summary>
public sealed class TrabajoDePush : BackgroundService
{
    private readonly IServiceScopeFactory _ambitos;
    private readonly OpcionesPush _o;
    private readonly OpcionesFondo _fondo;
    private readonly PulsosDeFondo _pulsos;
    private readonly IRelojSistema _reloj;
    private readonly ILogger<TrabajoDePush> _log;

    public TrabajoDePush(
        IServiceScopeFactory ambitos, IOptions<OpcionesPush> o, IOptions<OpcionesFondo> fondo,
        PulsosDeFondo pulsos, IRelojSistema reloj, ILogger<TrabajoDePush> log)
    {
        _ambitos = ambitos;
        _o = o.Value;
        _fondo = fondo.Value;
        _pulsos = pulsos;
        _reloj = reloj;
        _log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!_o.Activo)
        {
            _log.LogInformation("Push desactivado (faltan las claves Zass:Push): no se envían avisos push.");
            return;
        }

        await CicloDeFondo.CorrerAsync(UnaVueltaAsync, _pulsos.Avisos,
            TimeSpan.FromSeconds(Math.Max(1, _o.SondeoSegundos)), _fondo.Reposo, () => _reloj.Ahora, ct);
    }

    private async Task<Vuelta> UnaVueltaAsync(CancellationToken ct)
    {
        try
        {
            using var ambito = _ambitos.CreateScope();
            var procesador = ambito.ServiceProvider.GetRequiredService<ProcesadorDePush>();

            // Lote lleno: probablemente hay más esperando, no se duerme.
            if (await procesador.ProcesarLoteAsync(ct) >= _o.TamanoDeLote) return new Vuelta(HayMas: true);
            return new Vuelta(Proximo: await procesador.ProximoEnvioAsync(ct));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            // Solo el tipo: una excepción de base de datos puede traer datos de la fila.
            _log.LogError("Falló un ciclo de envío de push ({Tipo}); se reintenta.", ex.GetType().Name);
            return new Vuelta(Fallo: true);
        }
    }
}
