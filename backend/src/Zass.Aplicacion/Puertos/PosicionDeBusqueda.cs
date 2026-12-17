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
/// Donde quedo la ultima fila servida. Es lo que viaja en el cursor, y es EXACTAMENTE la
/// tupla por la que se ordena: si el cursor llevara menos, la pagina siguiente podria
/// repetir o saltarse a alguien con un empate.
///
/// `Tramo` es nulo en la busqueda por zona, que no ordena por distancia.
/// </summary>
public sealed record PosicionDeBusqueda(
    int? Tramo, bool Verificada, decimal Reputacion, int Resenas, Guid Id);
