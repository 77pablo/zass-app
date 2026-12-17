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
/// Lo que la consulta de texto recibe ya masticado: las formas y el grupo de cada una (ver
/// <c>TextoDeBusqueda.Grupos</c>), el punto desde el que se mide y el orden pedido.
/// </summary>
public sealed record CriteriosDeTexto(
    string[] Formas,
    int[] Grupos,
    double? Latitud,
    double? Longitud,
    int? ZonaId,
    string Orden,
    DateTime Ahora,
    int Limite,
    int Desplazamiento,
    bool SoloVerificados = false,
    decimal? CalificacionMinima = null,
    /// <summary>Radio en kilometros, ya validado. Nulo = sin limite.</summary>
    short? RadioKm = null);
