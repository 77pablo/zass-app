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
    // ---------------------------------------------------------------- S2

    private static void ConfigurarCredenciales(ModelBuilder b)
    {
        b.Entity<EntidadCertificadora>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Nombre).IsUnique();
            e.Property(x => x.Nombre).HasMaxLength(200).IsRequired();
        });

        b.Entity<Credencial>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Nombre).HasMaxLength(150).IsRequired();
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(30);
            e.HasIndex(x => new { x.PerfilPrestadorId, x.Estado });
            e.HasIndex(x => new { x.Estado, x.CreadaEn });

            // R-5 · no puede vencer antes de obtenerse
            e.ToTable(t => t.HasCheckConstraint("ck_credencial_fechas",
                "vence_en IS NULL OR vence_en > obtenida_en"));
            // R-6 · verificada exige verificador
            e.ToTable(t => t.HasCheckConstraint("ck_credencial_sello",
                "estado <> 'Verificada' OR sello_por IS NOT NULL"));

            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.EntidadCertificadora).WithMany()
                .HasForeignKey(x => x.EntidadCertificadoraId);
        });

        b.Entity<DocumentoCredencial>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ClaveAlmacenamiento).IsUnique();   // R-9
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(30);
            e.HasOne(x => x.Credencial).WithMany(c => c.Documentos)
                .HasForeignKey(x => x.CredencialId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Verificacion>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Resultado).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Motivo).HasConversion<string>().HasMaxLength(40);
            // R-7 · un rechazo no existe sin motivo
            e.ToTable(t => t.HasCheckConstraint("ck_verificacion_motivo",
                "resultado <> 'Rechazada' OR motivo IS NOT NULL"));
            e.HasOne(x => x.Credencial).WithMany(c => c.Verificaciones)
                .HasForeignKey(x => x.CredencialId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
