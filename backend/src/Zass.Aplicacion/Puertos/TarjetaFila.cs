using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>Una tarjeta de favorito, como sale de la base. Sin contacto: ver FavoritoDto.</summary>
public sealed record TarjetaFila(
    Guid Id, string Slug, string NombrePublico, string? UrlFoto, string? RubroNombre,
    string? ZonaPrincipal, bool Verificada, decimal? PromedioCalificacion, int TotalResenas);
