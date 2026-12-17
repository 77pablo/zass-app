using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>
/// N-08, el servicio externo de mapas. CS-10 lo necesita para pasar de una direccion
/// escrita a un punto.
///
/// Esta aparte del repositorio porque falla distinto: una base que no responde es una
/// caida; un geocodificador que no responde es un caso de uso previsto, el flujo 4B de
/// CU-03, donde el prestador elige su zona de una lista. Por eso devuelve Resultado y no
/// lanza, y por eso hoy existe una implementacion que siempre dice que no esta
/// disponible: el proveedor todavia no esta elegido.
/// </summary>
public interface IGeocodificador
{
    Task<Resultado<Punto>> GeocodificarAsync(string direccion, CancellationToken ct = default);
}
