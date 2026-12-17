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
    // --------------------------------------------------------- Transversal

    private static void ConfigurarSoporte(ModelBuilder b)
    {
        b.Entity<Notificacion>(e =>
        {
            e.HasKey(x => x.Id);
            // R-18 · impide el aviso duplicado
            e.HasIndex(x => x.ClaveIdempotencia).IsUnique();
            e.Property(x => x.ClaveIdempotencia).HasMaxLength(200).IsRequired();
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(40);
            e.Property(x => x.Canal).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Asunto).HasMaxLength(200);
            e.HasIndex(x => new { x.Estado, x.ProgramadaPara });
            e.HasIndex(x => new { x.DestinatarioId, x.EnviadaEn });
            // AUDITORIA-INDICES 3.c. Los recordatorios (JQ-3) preguntan por (cita_id, tipo) en
            // cada pasada de A-09 y al cancelar o reprogramar; sin esto, cada pregunta recorre la
            // tabla entera, que crece con CADA correo. Parcial: la mayoria de las notificaciones
            // no son de una cita, y para `cita_id = $1` el planificador lo usa igual.
            e.HasIndex(x => new { x.CitaId, x.Tipo }, "ix_notificacion_cita_tipo")
                .HasFilter("cita_id IS NOT NULL");
            e.HasOne(x => x.Destinatario).WithMany()
                .HasForeignKey(x => x.DestinatarioId).OnDelete(DeleteBehavior.Cascade);
        });

        // ES-3 · API-45. Un endpoint es de una sola cuenta (unico); se borra con la cuenta.
        b.Entity<SuscripcionPush>(e =>
        {
            e.ToTable("suscripciones_push");
            e.HasKey(x => x.Id);
            e.Property(x => x.Endpoint).HasMaxLength(2048).IsRequired();
            e.HasIndex(x => x.Endpoint).IsUnique();
            e.Property(x => x.ClaveP256dh).HasMaxLength(200).IsRequired();
            e.Property(x => x.ClaveAuth).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.UsuarioId);
            e.HasOne(x => x.Usuario).WithMany()
                .HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        });

        // ES-3b · API-43. Una fila por persona y tipo, solo cuando apago algun canal; se borra con la cuenta.
        b.Entity<PreferenciaAviso>(e =>
        {
            e.ToTable("preferencias_aviso");
            e.HasKey(x => new { x.UsuarioId, x.Tipo });
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(30);
            e.HasOne(x => x.Usuario).WithMany()
                .HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        });

        // A-09 · CC-08. El horario y la reserva del planificador, en la base y no en el proceso:
        // con varias replicas de la API, la memoria de una no sabe lo que hizo la otra.
        b.Entity<TrabajoDeFondo>(e =>
        {
            e.HasKey(x => x.Nombre);
            e.Property(x => x.Nombre).HasMaxLength(60);
            e.Property(x => x.UltimoResumen).HasMaxLength(300);
        });

        b.Entity<RegistroAuditoria>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Accion).HasMaxLength(80).IsRequired();
            e.Property(x => x.Entidad).HasMaxLength(60).IsRequired();
            e.Property(x => x.Contexto).HasColumnType("jsonb");
            e.HasIndex(x => new { x.Entidad, x.EntidadId, x.OcurridoEn });
            e.HasIndex(x => new { x.ActorId, x.OcurridoEn });
        });
    }
}
