using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Zass.Dominio.Agenda;
using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Notificaciones;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Infraestructura.Datos;

public partial class ZassDbContext : DbContext
{
    // ------------------------------------------------- MOD-05, solo lectura

    private static void ConfigurarBusqueda(ModelBuilder b)
    {
        // El resultado de la consulta de CU-08 no es una tabla ni una vista: es la forma
        // de una consulta. Se declara sin clave y sin tabla para que EF Core pueda
        // materializarla desde FromSqlInterpolated sin creer que existe en la base, y
        // para que ninguna migracion intente crearla.
        b.Entity<FilaDeBusqueda>(e =>
        {
            e.HasNoKey();
            e.ToView(null);
        });
        b.Entity<FilaDeTexto>(e =>
        {
            e.HasNoKey();
            e.ToView(null);
        });
    }
}
