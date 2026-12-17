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
    // ---------------------------------------------------------------- S4

    private static void ConfigurarAgenda(ModelBuilder b)
    {
        b.Entity<Disponibilidad>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.PerfilPrestadorId, x.DiaSemana });
            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PrestadorServicio).WithMany()
                .HasForeignKey(x => x.PrestadorServicioId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<BloqueHorario>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            // R-3 · sin bloques invertidos ni de duracion cero
            e.ToTable(t => t.HasCheckConstraint("ck_bloque_rango", "fin_en > inicio_en"));
            e.HasIndex(x => new { x.PerfilPrestadorId, x.InicioEn });
            e.HasIndex(x => new { x.PrestadorServicioId, x.InicioEn, x.Estado });
            // Índice para acelerar el borrado masivo de bloques libres
            e.HasIndex(x => new { x.DisponibilidadId, x.Estado, x.InicioEn }, "ix_bloque_disponibilidad_estado_inicio");
            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.PrestadorServicio).WithMany()
                .HasForeignKey(x => x.PrestadorServicioId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<BloqueoAgenda>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.PerfilPrestadorId, x.DesdeEn });
        });

        b.Entity<Cita>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Codigo).IsUnique();
            e.Property(x => x.Codigo).HasMaxLength(12).IsRequired();
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.Modo).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.NotaBuscador).HasMaxLength(500);
            e.Property(x => x.Version).IsConcurrencyToken();          // CC-02

            // T10 · «Indica quien falto». Texto, como los demas enums, y NOT NULL con 'Nadie'
            // por omision: las citas que ya existen no ocurrieron en disputa.
            e.Property(x => x.QuienFalto).HasConversion<string>().HasMaxLength(20)
                .IsRequired().HasDefaultValue(FaltaEnCita.Nadie);

            // «Quien falto» solo tiene sentido si la cita no ocurrio. Esto impide el estado
            // imposible: una cita realizada con alguien marcado como ausente. No es decoracion:
            // si una ruta nueva olvidara limpiarlo, la elegibilidad de resena empezaria a decir
            // que si justo donde la decision de Pablo dice que no.
            e.ToTable(t => t.HasCheckConstraint("ck_cita_quien_falto",
                "quien_falto = 'Nadie' OR estado = 'NoAsistio'"));

            // La cola interna de revision se consulta por aqui. Parcial: las citas en disputa
            // son una minoria, y un indice sobre toda la columna no serviria para encontrarlas.
            e.HasIndex(x => x.QuienFalto)
                .HasFilter("quien_falto = 'Discrepancia'")
                .HasDatabaseName("ix_cita_en_disputa");

            // ---------------------------------------------------------------
            // R-1 · LA RESTRICCION MAS IMPORTANTE DEL SISTEMA
            // Un bloque admite exactamente una cita activa. Indice unico parcial:
            // solo cuentan los estados que ocupan el bloque. Si el codigo tuviera
            // un error, la base igual se niega.
            // ---------------------------------------------------------------
            e.HasIndex(x => x.BloqueHorarioId)
                .IsUnique()
                .HasFilter("estado IN ('Solicitada','Confirmada')")
                .HasDatabaseName("ux_cita_bloque_activo");

            // CC-04 · idempotencia
            e.HasIndex(x => x.ClaveIdempotencia).IsUnique()
                .HasFilter("clave_idempotencia IS NOT NULL");

            // R-10 · ninguna cita es origen de si misma
            e.ToTable(t => t.HasCheckConstraint("ck_cita_origen",
                "cita_origen_id IS NULL OR cita_origen_id <> id"));

            e.HasIndex(x => new { x.BuscadorId, x.Estado });
            e.HasIndex(x => new { x.PerfilPrestadorId, x.Estado });
            e.HasIndex(x => x.CitaOrigenId);

            // El indice de la clave foranea, que NO es el de arriba.
            //
            // PostgreSQL no crea indice al declarar un FOREIGN KEY, y `ux_cita_bloque_activo`
            // no sirve para esto: es parcial (`estado IN ('Solicitada','Confirmada')`) y el
            // planificador no puede deducir ese filtro de un `bloque_horario_id = $1`.
            //
            // La FK es `RESTRICT` (R-8), asi que PostgreSQL comprueba la tabla de citas ANTES
            // de dejar borrar cada bloque, y `RepositorioAgenda.QuitarBloquesLibresDeAsync`
            // borra «hasta cientos de filas» en UNA sentencia: la comprobacion corre una vez
            // por fila borrada. Medido con `enable_seqscan = off` y EXPLAIN el 14-nov-2026:
            // sin este indice es Seq Scan. Con 10.000 citas acumuladas, un prestador que
            // edita su disponibilidad lee ~2.000.000 de filas bajo el bloqueo de la
            // transaccion. Hoy no se nota porque `citas` tiene 0 filas.
            //
            // OJO con la forma de declararlo: `HasIndex(x => x.BloqueHorarioId)` NO sirve aqui.
            // EF indexa por conjunto de propiedades, asi que esa llamada **reemplaza** al
            // indice que ya existe sobre la misma columna, y la migracion que genera es un
            // RenameIndex de `ux_cita_bloque_activo` -> `ix_cita_bloque_horario`: la
            // restriccion R-1, la que impide la doble reserva, DESAPARECE sin que nadie lo
            // pida. Visto y descartado el 14-nov-2026 leyendo la migracion generada. La
            // sobrecarga con nombre crea un indice que convive con el otro.
            e.HasIndex(new[] { nameof(Cita.BloqueHorarioId) }, "ix_cita_bloque_horario");

            // R-8 · no se borra un bloque con cita viva
            e.HasOne(x => x.BloqueHorario).WithOne(bl => bl.Cita)
                .HasForeignKey<Cita>(x => x.BloqueHorarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Buscador).WithMany().HasForeignKey(x => x.BuscadorId);
            e.HasOne(x => x.PrestadorServicio).WithMany()
                .HasForeignKey(x => x.PrestadorServicioId);
            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId);
        });

        b.Entity<CambioCita>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.EstadoAnterior).HasConversion<string>().HasMaxLength(30);
            e.Property(x => x.EstadoNuevo).HasConversion<string>().HasMaxLength(30);
            e.HasIndex(x => new { x.CitaId, x.OcurridoEn });
            e.HasOne<Cita>().WithMany(c => c.Cambios)
                .HasForeignKey(x => x.CitaId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
