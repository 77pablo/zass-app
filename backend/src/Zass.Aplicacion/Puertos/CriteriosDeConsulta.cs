using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>Lo que los dos caminos de la consulta tienen en comun.</summary>
public sealed record CriteriosDeConsulta(
    short RubroId,
    int ZonaId,
    int? ServicioId,
    bool SoloVerificados,
    decimal? CalificacionMinima,
    DateTime Ahora,
    int Limite);
