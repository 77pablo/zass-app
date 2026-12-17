using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>Una fila de la busqueda por texto. Como FilaDeBusqueda: lleva los metros, y el servicio los redondea.</summary>
public class FilaDeTexto
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = "";
    public string NombrePublico { get; set; } = "";
    public string? Descripcion { get; set; }
    public string? UrlFoto { get; set; }
    public string? RubroNombre { get; set; }
    public string? ZonaPrincipal { get; set; }
    public double? Metros { get; set; }
    public int? Tramo { get; set; }
    public bool TieneVerificada { get; set; }
    public decimal? PromedioCalificacion { get; set; }
    public decimal ReputacionOrden { get; set; }
    public int TotalResenas { get; set; }
    public int? PrecioDesde { get; set; }

    /// <summary>Cuantas personas cumplen la busqueda en total, no solo en esta pagina.</summary>
    public long TotalFilas { get; set; }
}
