using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

public sealed record RecienLlegadoFila(
    string Slug, string NombrePublico, string? RubroNombre, string? ZonaPrincipal, bool Verificada,
    string? UrlFoto = null);
