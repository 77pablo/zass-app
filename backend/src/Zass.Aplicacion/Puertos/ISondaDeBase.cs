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
/// La sonda de disponibilidad de /api/salud/lista: ?puede esta replica SERVIR, no solo
/// conectarse? Una base que acepta conexiones pero no tiene PostGIS deja la busqueda —el
/// producto entero— en 500, y eso tiene que contar como no-lista.
///
/// Es un puerto y no una consulta dentro del endpoint porque los endpoints no hablan con la
/// base (la prueba de arquitectura «los endpoints no tocan la base ni los repositorios» lo
/// exige, y el motivo de fondo es que el dia que cambie como se comprueba la base se cambia
/// en un solo sitio).
///
/// NUNCA lanza: devuelve false y deja el motivo en el registro. La ruta es publica y el texto
/// de un error de Npgsql lleva el host y la cadena de conexion.
/// </summary>
public interface ISondaDeBase
{
    Task<bool> RespondeAsync(CancellationToken ct = default);
}
