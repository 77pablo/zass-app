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
    // ---------------------------------------------------------------- S5

    private static void ConfigurarReputacion(ModelBuilder b)
    {
        b.Entity<Contacto>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Origen).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Canal).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => new { x.BuscadorId, x.PerfilPrestadorId, x.OcurridoEn });
            e.HasOne(x => x.Buscador).WithMany().HasForeignKey(x => x.BuscadorId);
            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Cita).WithMany().HasForeignKey(x => x.CitaId);
        });

        b.Entity<Resena>(e =>
        {
            e.HasKey(x => x.Id);
            // R-11 · obligatorio y unico. Media defensa de la elegibilidad.
            e.HasIndex(x => x.ContactoId).IsUnique();
            e.Property(x => x.Comentario).HasMaxLength(1500).IsRequired();
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(30);
            // R-12 y R-13
            e.ToTable(t =>
            {
                t.HasCheckConstraint("ck_resena_calificacion",
                    "calificacion BETWEEN 1 AND 5");
                t.HasCheckConstraint("ck_resena_comentario",
                    "char_length(comentario) BETWEEN 20 AND 1500");
            });
            e.HasIndex(x => new { x.PerfilPrestadorId, x.Estado, x.PublicadaEn });
            e.HasOne(x => x.Contacto).WithOne(c => c.Resena)
                .HasForeignKey<Resena>(x => x.ContactoId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Autor).WithMany().HasForeignKey(x => x.AutorId);
        });

        b.Entity<RespuestaResena>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ResenaId).IsUnique();     // R-14
            e.Property(x => x.Texto).HasMaxLength(1000).IsRequired();
            e.HasOne(x => x.Resena).WithOne(r => r.Respuesta)
                .HasForeignKey<RespuestaResena>(x => x.ResenaId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ReporteResena>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Motivo).HasConversion<string>().HasMaxLength(40);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(30);
            // R-19 · nadie resuelve su propio reporte
            e.ToTable(t => t.HasCheckConstraint("ck_reporte_moderador",
                "resuelto_por IS NULL OR resuelto_por <> reportado_por"));
            e.HasIndex(x => x.Estado);
            e.HasOne(x => x.Resena).WithMany(r => r.Reportes)
                .HasForeignKey(x => x.ResenaId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
