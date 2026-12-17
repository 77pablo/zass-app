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
    // ---------------------------------------------------------------- S6

    private static void ConfigurarTarjetas(ModelBuilder b)
    {
        b.Entity<Tarjeta>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.UrlEstable).IsUnique();   // R-15
            e.Property(x => x.UrlEstable).HasMaxLength(20).IsRequired();
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            // R-16 · dos tarjetas vivas no comparten codigo
            e.HasIndex(x => x.HashCodigoActivacion).IsUnique()
                .HasFilter("estado = 'Emitida' AND hash_codigo_activacion IS NOT NULL");
            // R-17 · tarjeta activa sin dueno es imposible
            e.ToTable(t => t.HasCheckConstraint("ck_tarjeta_dueno",
                "estado <> 'Activa' OR perfil_prestador_id IS NOT NULL"));
            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId);
        });

        b.Entity<EscaneoTarjeta>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Medio).HasConversion<string>().HasMaxLength(10);
            e.HasIndex(x => new { x.TarjetaId, x.OcurridoEn });
            e.HasOne(x => x.Tarjeta).WithMany(t => t.Escaneos)
                .HasForeignKey(x => x.TarjetaId).OnDelete(DeleteBehavior.Cascade);
            // Sin columna de identidad del visitante (R-20).
        });
    }
}
