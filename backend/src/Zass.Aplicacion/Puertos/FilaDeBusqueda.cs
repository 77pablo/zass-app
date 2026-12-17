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
/// Una fila cruda de la consulta de busqueda.
///
/// Es una clase con propiedades asignables, y no un record posicional, porque EF Core la
/// materializa desde SQL: se declara aqui —en la capa que la necesita— y
/// <c>ZassDbContext</c> la configura como tipo sin clave. La flecha de dependencia sigue
/// apuntando de infraestructura hacia aqui.
///
/// `Metros` es la distancia EXACTA y no sale nunca de la capa de aplicacion: el servicio
/// la convierte en el texto redondeado de RN-S3-03 antes de armar el resultado publico.
/// </summary>
public class FilaDeBusqueda
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = "";
    public string NombrePublico { get; set; } = "";
    public string? Descripcion { get; set; }
    public string? UrlFoto { get; set; }
    public short RubroId { get; set; }
    public string? ZonaPrincipal { get; set; }
    public double? Metros { get; set; }

    /// <summary>El kilometro entero que se muestra, calculado por la base. Nulo sin punto.</summary>
    public int? Tramo { get; set; }

    public bool TieneVerificada { get; set; }

    /// <summary>
    /// El promedio TAL COMO ESTA GUARDADO. Con menos de 3 resenas no es publico (RN-S5-11):
    /// el servicio decide si se muestra, y este campo nunca se usa para ordenar.
    /// </summary>
    public decimal? PromedioCalificacion { get; set; }

    /// <summary>
    /// Lo que cuenta para ORDENAR: el promedio si es publico, y -1 si no. Es un campo
    /// aparte del anterior a proposito: ordenar por el promedio guardado hacia que quien
    /// tiene 2 resenas de 5 estrellas pasara delante de quien tiene 4,6 con 12, por un
    /// numero que la pantalla ni siquiera muestra.
    /// </summary>
    public decimal ReputacionOrden { get; set; }

    public int TotalResenas { get; set; }
}
