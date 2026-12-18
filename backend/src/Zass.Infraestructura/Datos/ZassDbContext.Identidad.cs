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
    // ---------------------------------------------------------------- S1

    private static void ConfigurarIdentidad(ModelBuilder b)
    {
        b.Entity<Usuario>(e =>
        {
            e.HasKey(x => x.Id);
            // citext: Pablo@correo.cl y pablo@correo.cl son la misma persona
            e.Property(x => x.Correo).HasColumnType("citext").IsRequired();
            e.HasIndex(x => x.Correo).IsUnique();
            // Auditoria 17-dic-2026, hallazgo 2: una bandeja, una cuenta. Lo mantiene la entidad (al
            // asignar Correo) y la columna es text: el valor ya viene en minusculas. Sin filtro, como
            // el de correo: la baja reescribe el correo, y con el el canonico, en vez de conservarlo.
            e.Property(x => x.CorreoCanonico).HasColumnType("text").IsRequired();
            e.HasIndex(x => x.CorreoCanonico).IsUnique().HasDatabaseName("ux_usuarios_correo_canonico");
            e.Property(x => x.Nombre).HasMaxLength(150).IsRequired();
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(30);
            // Registro completo (20-nov-2026). Todas opcionales en la base: las cuentas de antes
            // no las tienen; lo que las exige al registrarse es el validador de API-08.
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20)
                .HasDefaultValue(TipoCuenta.Particular).HasSentinel(TipoCuenta.Particular);
            e.Property(x => x.Apellido).HasMaxLength(100);
            e.Property(x => x.Rut).HasMaxLength(12);
            e.HasIndex(x => x.Rut).IsUnique().HasFilter("rut IS NOT NULL");
            e.Property(x => x.Telefono).HasMaxLength(20);
            e.Property(x => x.RazonSocial).HasMaxLength(200);
            e.HasIndex(x => x.TokenVerificacion);
            e.HasIndex(x => x.TokenRecuperacion);
            // MFA (22-nov-2026). El desafio se busca por su hash en el segundo paso.
            e.Property(x => x.MfaDesafioHash).HasMaxLength(64);
            e.HasIndex(x => x.MfaDesafioHash).HasFilter("mfa_desafio_hash IS NOT NULL");
            // «No fui yo» (25-nov-2026): el enlace del correo se busca por su hash.
            e.Property(x => x.MfaRevocacionHash).HasMaxLength(64);
            e.HasIndex(x => x.MfaRevocacionHash).HasFilter("mfa_revocacion_hash IS NOT NULL");
            // Sello de seguridad (22-nov-2026): GUID «N» de 32 caracteres. El valor por defecto de la
            // columna solo cubre las filas que ya existian; las nuevas lo traen desde el dominio.
            e.Property(x => x.SelloSeguridad).HasMaxLength(32)
                .HasDefaultValue("00000000000000000000000000000000");
        });

        b.Entity<Rol>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.Codigo).IsUnique();
            e.Property(x => x.Codigo).HasMaxLength(30).IsRequired();

            // TBL-02 es catalogo, no dato de ejemplo: va en el esquema y no en una
            // siembra aparte. Sin estas cinco filas ningun registro puede completarse,
            // porque ServicioRegistro busca el rol por codigo antes de crear la cuenta.
            // Los identificadores son fijos a proposito (ValueGeneratedNever).
            e.HasData(
                new Rol { Id = 1, Codigo = "buscador",      Nombre = "Buscador",      EsInterno = false },
                new Rol { Id = 2, Codigo = "prestador",     Nombre = "Prestador",     EsInterno = false },
                new Rol { Id = 3, Codigo = "verificador",   Nombre = "Verificador",   EsInterno = true  },
                new Rol { Id = 4, Codigo = "moderador",     Nombre = "Moderador",     EsInterno = true  },
                new Rol { Id = 5, Codigo = "administrador", Nombre = "Administrador", EsInterno = true  });
        });

        b.Entity<UsuarioRol>(e =>
        {
            e.HasKey(x => new { x.UsuarioId, x.RolId });
            e.HasOne(x => x.Usuario).WithMany(u => u.Roles)
                .HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Rol).WithMany().HasForeignKey(x => x.RolId);
        });

        b.Entity<Sesion>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.HashToken).IsUnique();
            e.HasIndex(x => x.UsuarioId);
            e.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PerfilPrestador>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.UsuarioId).IsUnique();
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Slug).HasMaxLength(120).IsRequired();
            e.Property(x => x.NombrePublico).HasMaxLength(150).IsRequired();
            e.Property(x => x.Descripcion).HasMaxLength(Limites.DescripcionMaxima);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.OrigenUbicacion).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.PromedioCalificacion).HasPrecision(2, 1);

            // CC-02 · version optimista
            e.Property(x => x.Version).IsConcurrencyToken();

            // `ubicacion_exacta` existe en la base pero NO esta en este modelo, a
            // proposito. La genera PostgreSQL desde latitud y longitud, y la crea la
            // migracion UbicacionFueraDelModelo con SQL directo, junto con su indice
            // GIST.
            //
            // Por que no mapearla: al declararla aqui, EF Core intentaba leerla de
            // vuelta despues de cada INSERT y fallaba, porque `geography` no se
            // convierte a string. La alternativa era meter NetTopologySuite en el
            // mapeo, y la decision del documento es justamente la contraria: la
            // busqueda por cercania va con FromSqlInterpolated, que no pasa por el
            // modelo. Una columna que ninguna consulta de EF Core necesita no tiene
            // por que estar en el modelo.

            e.HasIndex(x => new { x.Estado, x.RubroId });
            e.HasOne(x => x.Usuario).WithOne(u => u.PerfilPrestador)
                .HasForeignKey<PerfilPrestador>(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Rubro).WithMany().HasForeignKey(x => x.RubroId);
        });

        b.Entity<FotoTrabajo>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.PerfilPrestadorId, x.Orden });
            e.Property(x => x.ClaveAlmacen).HasMaxLength(200).IsRequired();
            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<PerfilBuscador>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.UsuarioId).IsUnique();
            e.HasOne(x => x.Usuario).WithOne(u => u.PerfilBuscador)
                .HasForeignKey<PerfilBuscador>(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ZonaInteres).WithMany().HasForeignKey(x => x.ZonaInteresId);
        });
    }
}
