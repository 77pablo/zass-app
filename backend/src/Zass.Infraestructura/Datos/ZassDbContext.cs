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
    public ZassDbContext(DbContextOptions<ZassDbContext> opciones) : base(opciones) { }

    // S1 · Identidad y perfiles
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Rol> Roles => Set<Rol>();
    public DbSet<UsuarioRol> UsuarioRoles => Set<UsuarioRol>();
    public DbSet<Sesion> Sesiones => Set<Sesion>();
    public DbSet<PerfilPrestador> PerfilesPrestador => Set<PerfilPrestador>();
    public DbSet<PerfilBuscador> PerfilesBuscador => Set<PerfilBuscador>();
    public DbSet<FotoTrabajo> FotosDeTrabajo => Set<FotoTrabajo>();

    // Catalogo y geografia
    public DbSet<Rubro> Rubros => Set<Rubro>();
    public DbSet<Servicio> Servicios => Set<Servicio>();
    public DbSet<PrestadorServicio> PrestadorServicios => Set<PrestadorServicio>();
    public DbSet<Zona> Zonas => Set<Zona>();
    public DbSet<CoberturaPrestador> Coberturas => Set<CoberturaPrestador>();

    // S2 · Credenciales
    public DbSet<EntidadCertificadora> EntidadesCertificadoras => Set<EntidadCertificadora>();
    public DbSet<Credencial> Credenciales => Set<Credencial>();
    public DbSet<DocumentoCredencial> DocumentosCredencial => Set<DocumentoCredencial>();
    public DbSet<Verificacion> Verificaciones => Set<Verificacion>();

    // S4 · Agenda
    public DbSet<Disponibilidad> Disponibilidades => Set<Disponibilidad>();
    public DbSet<BloqueHorario> Bloques => Set<BloqueHorario>();
    public DbSet<BloqueoAgenda> BloqueosAgenda => Set<BloqueoAgenda>();
    public DbSet<Cita> Citas => Set<Cita>();
    public DbSet<CambioCita> CambiosCita => Set<CambioCita>();

    // S5 · Reputacion
    public DbSet<Contacto> Contactos => Set<Contacto>();
    public DbSet<Resena> Resenas => Set<Resena>();
    public DbSet<RespuestaResena> RespuestasResena => Set<RespuestaResena>();
    public DbSet<ReporteResena> ReportesResena => Set<ReporteResena>();

    // S6 · Tarjetas
    public DbSet<Tarjeta> Tarjetas => Set<Tarjeta>();
    public DbSet<EscaneoTarjeta> Escaneos => Set<EscaneoTarjeta>();

    // S7 · Suscripciones
    public DbSet<Plan> Planes => Set<Plan>();
    public DbSet<Suscripcion> Suscripciones => Set<Suscripcion>();
    public DbSet<Pago> Pagos => Set<Pago>();
    public DbSet<CupoFundador> CuposFundador => Set<CupoFundador>();
    public DbSet<IntentoDePago> IntentosDePago => Set<IntentoDePago>();
    public DbSet<Cupon> Cupones => Set<Cupon>();
    public DbSet<CanjeDeCupon> CanjesDeCupon => Set<CanjeDeCupon>();

    // Transversal
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<SuscripcionPush> SuscripcionesPush => Set<SuscripcionPush>();
    public DbSet<PreferenciaAviso> PreferenciasAviso => Set<PreferenciaAviso>();

    /// <summary>
    /// ES-3. Antes de guardar, a cada aviso de correo nuevo que admite push se le agrega su gemela
    /// de push, pero SOLO si el destinatario tiene algun navegador registrado (una consulta para
    /// todo el lote, y ninguna si no hay avisos nuevos). Va aqui y no en cada caso de uso: son
    /// trece lugares que encolan, y el dia que se agregue uno mas no hay que acordarse de nada.
    /// Lo que se encolo ANTES de activar el push lo recoge API-45 (EncolarGemelasPendientesAsync).
    /// </summary>
    public override async Task<int> SaveChangesAsync(bool aceptarTodo, CancellationToken ct = default)
    {
        await AgregarGemelasPushAsync(ct);
        return await base.SaveChangesAsync(aceptarTodo, ct);
    }

    public override int SaveChanges(bool aceptarTodo)
    {
        AgregarGemelasPushAsync(default).GetAwaiter().GetResult();
        return base.SaveChanges(aceptarTodo);
    }

    private async Task AgregarGemelasPushAsync(CancellationToken ct)
    {
        var nuevos = ChangeTracker.Entries<Notificacion>()
            .Where(e => e.State == EntityState.Added && AvisosPush.LlevaGemela(e.Entity))
            .Select(e => e.Entity).ToList();
        if (nuevos.Count == 0) return;

        var claves = ChangeTracker.Entries<Notificacion>()
            .Select(e => e.Entity.ClaveIdempotencia).ToHashSet();
        var destinatarios = nuevos.Select(n => n.DestinatarioId).Distinct().ToList();
        var conPush = (await SuscripcionesPush.AsNoTracking()
            .Where(s => destinatarios.Contains(s.UsuarioId))
            .Select(s => s.UsuarioId).Distinct().ToListAsync(ct)).ToHashSet();

        foreach (var aviso in nuevos.Where(n => conPush.Contains(n.DestinatarioId)))
        {
            var gemela = AvisosPush.Gemela(aviso);
            if (claves.Add(gemela.ClaveIdempotencia)) Notificaciones.Add(gemela);
        }
    }
    public DbSet<RegistroAuditoria> Auditoria => Set<RegistroAuditoria>();
    public DbSet<TrabajoDeFondo> TrabajosDeFondo => Set<TrabajoDeFondo>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.HasPostgresExtension("postgis");
        b.HasPostgresExtension("citext");

        ConfigurarIdentidad(b);
        ConfigurarCatalogo(b);
        ConfigurarCredenciales(b);
        ConfigurarAgenda(b);
        ConfigurarReputacion(b);
        ConfigurarTarjetas(b);
        ConfigurarBusqueda(b);
        ConfigurarSuscripciones(b);
        ConfigurarSoporte(b);

        AplicarConvenciones(b);
    }

    // ------------------------------------------------------- Configuracion por subsistema
    // Cada ConfigurarXxx vive en ZassDbContext.Xxx.cs (partial). OnModelCreating los llama en el mismo orden.

    // ------------------------------------------------------- Convenciones

    /// <summary>
    /// Nombres en snake_case, igual que el modelo documentado, y listas de texto
    /// como arreglos de PostgreSQL.
    /// </summary>
    private static void AplicarConvenciones(ModelBuilder b)
    {
        foreach (var tipo in b.Model.GetEntityTypes())
        {
            var tabla = tipo.GetTableName();
            if (tabla is not null) tipo.SetTableName(ASnake(tabla));

            foreach (var prop in tipo.GetProperties())
                prop.SetColumnName(ASnake(prop.GetColumnName()));

            foreach (var clave in tipo.GetKeys())
                clave.SetName(ASnake(clave.GetName() ?? ""));

            foreach (var fk in tipo.GetForeignKeys())
                fk.SetConstraintName(ASnake(fk.GetConstraintName() ?? ""));

            foreach (var idx in tipo.GetIndexes())
                idx.SetDatabaseName(ASnake(idx.GetDatabaseName() ?? ""));
        }

        // Listas de texto -> text[]
        b.Entity<Resena>().Property(x => x.Aspectos).HasColumnType("text[]");
        // CU-04. Con valor por omision en la base: las filas que ya existen quedan con la lista
        // vacia al migrar, y no con un nulo que el modelo no sabria leer.
        b.Entity<PerfilBuscador>().Property(x => x.RubrosInteres)
            .HasColumnType("smallint[]")
            .HasDefaultValueSql("'{}'::smallint[]");
        b.Entity<PerfilBuscador>().Property(x => x.Favoritos)
            .HasConversion(
                v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                v => JsonSerializer.Deserialize<List<Guid>>(v, (JsonSerializerOptions?)null)
                     ?? new List<Guid>(),
                new ValueComparer<List<Guid>>(
                    (a, c) => a != null && c != null && a.SequenceEqual(c),
                    v => v.Aggregate(0, (h, x) => HashCode.Combine(h, x.GetHashCode())),
                    v => v.ToList()))
            .HasColumnType("jsonb");
    }

    private static string ASnake(string nombre)
    {
        if (string.IsNullOrEmpty(nombre)) return nombre;
        var sb = new StringBuilder(nombre.Length + 8);
        for (var i = 0; i < nombre.Length; i++)
        {
            var c = nombre[i];
            if (char.IsUpper(c))
            {
                if (i > 0 && nombre[i - 1] != '_') sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }
}
