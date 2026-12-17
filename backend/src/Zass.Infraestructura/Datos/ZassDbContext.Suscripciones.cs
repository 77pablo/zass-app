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
    // ---------------------------------------------------------------- S7

    private static void ConfigurarSuscripciones(ModelBuilder b)
    {
        b.Entity<Plan>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.HasIndex(x => x.Codigo).IsUnique();
            e.Property(x => x.Codigo).HasMaxLength(30).IsRequired();
            e.Property(x => x.Nombre).HasMaxLength(80).IsRequired();

            // Los tres planes se siembran con el esquema, igual que los roles de
            // TBL-02. Sin el de prueba, IniciarPruebaAsync no tiene con que arrancar
            // y NADIE llegaria nunca a estar vigente: con RN-S3-09, eso seria una
            // busqueda permanentemente vacia. Los de pago son la salida de la
            // prueba: mensual es el precio normal; fundador son los primeros 50
            // cupos a precio de lanzamiento (el cupo vive en su propia tabla, con
            // sus 50 filas sembradas; RN-S7-06).
            e.HasData(
                new Plan
                {
                    Id = 1,
                    Codigo = "prueba",
                    Nombre = "Prueba",
                    Descripcion = "30 días para publicar tu perfil y aparecer en las búsquedas.",
                    PrecioMensual = 0,
                    DiasPrueba = 30,
                    MaxServicios = 10,
                    MaxTarjetas = 1,
                    PermiteCredenciales = true,
                    Activo = true,
                    MaxFotosTrabajos = 0,
                    PermiteEstadisticas = false,
                    VerificacionPrioritaria = false,
                },
                new Plan
                {
                    Id = 2,
                    Codigo = "mensual",
                    Nombre = "ZASS! Esencial",
                    Descripcion = "Para empezar: tu ficha en la búsqueda, agenda en línea, reseñas y sello Verificado. Hasta 5 servicios.",
                    PrecioMensual = 7990,
                    DiasPrueba = 0,
                    MaxServicios = 5,
                    MaxTarjetas = 1,
                    PermiteCredenciales = true,
                    Activo = true,
                    MaxFotosTrabajos = 0,
                    PermiteEstadisticas = false,
                    VerificacionPrioritaria = false,
                },
                new Plan
                {
                    Id = 3,
                    Codigo = "fundador",
                    Nombre = "ZASS! Fundador",
                    Descripcion = "Todo lo del plan Profesional a precio de lanzamiento, congelado mientras mantengas tu suscripción activa. Solo para las primeras 50 personas.",
                    PrecioMensual = 5990,
                    DiasPrueba = 0,
                    MaxServicios = 15,
                    MaxTarjetas = 3,
                    PermiteCredenciales = true,
                    Activo = true,
                    MaxFotosTrabajos = 12,
                    PermiteEstadisticas = true,
                    VerificacionPrioritaria = true,
                },
                new Plan
                {
                    Id = 4,
                    Codigo = "profesional",
                    Nombre = "ZASS! Profesional",
                    Descripcion = "Para quien vive de su trabajo: estadísticas de tu ficha, fotos de tus trabajos, verificación prioritaria, hasta 15 servicios y 3 tarjetas.",
                    PrecioMensual = 12990,
                    DiasPrueba = 0,
                    MaxServicios = 15,
                    MaxTarjetas = 3,
                    PermiteCredenciales = true,
                    Activo = true,
                    MaxFotosTrabajos = 12,
                    PermiteEstadisticas = true,
                    VerificacionPrioritaria = true,
                },
                new Plan
                {
                    Id = 5,
                    Codigo = "equipo",
                    Nombre = "ZASS! Equipo",
                    Descripcion = "Para estudios, consultas y talleres: hasta 5 profesionales, cada uno con todo lo del Profesional. Próximamente.",
                    PrecioMensual = 24990,
                    DiasPrueba = 0,
                    MaxServicios = 15,
                    MaxTarjetas = 10,
                    PermiteCredenciales = true,
                    Activo = false,
                    MaxFotosTrabajos = 12,
                    PermiteEstadisticas = true,
                    VerificacionPrioritaria = true,
                });
        });

        b.Entity<Suscripcion>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            // Un prestador, una suscripcion vigente
            e.HasIndex(x => x.PerfilPrestadorId).IsUnique()
                .HasFilter("estado IN ('Prueba','Activa')")
                .HasDatabaseName("ux_suscripcion_vigente");
            e.HasIndex(x => new { x.Estado, x.VigenteHasta });

            // Igual que en `citas`: `ux_suscripcion_vigente` es parcial y no cubre la clave
            // foranea. Esta FK es `CASCADE`, y ademas esta columna es la de la consulta mas
            // caliente del producto —«¿este prestador esta al dia?»—, que ordena por
            // `inicia_en` y toma la primera. Con `inicia_en` descendente de segunda columna,
            // ese ORDER BY ... LIMIT 1 sale del indice sin ordenar nada.
            e.HasIndex(x => new { x.PerfilPrestadorId, x.IniciaEn })
                .IsDescending(false, true)
                .HasDatabaseName("ix_suscripcion_perfil_inicia");

            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId);
        });

        b.Entity<Pago>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Moneda).HasMaxLength(3);
            e.Property(x => x.ReferenciaPasarela).HasMaxLength(100);
            e.HasIndex(x => new { x.SuscripcionId, x.CreadoEn });
            e.HasOne(x => x.Suscripcion).WithMany(s => s.Pagos)
                .HasForeignKey(x => x.SuscripcionId).OnDelete(DeleteBehavior.Cascade);

            // LA restriccion que hace que la misma confirmacion no regale dos meses. No es
            // una comprobacion en C# que una condicion de carrera pueda saltarse: es la
            // base negandose a insertar un segundo pago para el mismo intento.
            //
            // Parcial porque la columna es nula en los pagos registrados a mano, y sin el
            // filtro dos nulos chocarian... en realidad no, PostgreSQL considera distintos
            // dos NULL en un unico. El filtro esta igual para que el indice solo cubra las
            // filas que importan y se lea en el catalogo que es exactamente eso.
            e.HasIndex(x => x.IntentoDePagoId).IsUnique()
                .HasFilter("intento_de_pago_id IS NOT NULL")
                .HasDatabaseName("ux_pago_intento");
        });

        b.Entity<IntentoDePago>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            // Como texto y no como numero: una fila de pagos se lee a mano mas veces de
            // las que uno cree, y «Inscripcion» se entiende y un 1 no.
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            e.Property(x => x.Moneda).HasMaxLength(3);
            e.Property(x => x.Pasarela).HasMaxLength(30).IsRequired();
            e.Property(x => x.ClaveIdempotencia).HasMaxLength(120).IsRequired();
            e.Property(x => x.CodigoCupon).HasMaxLength(30);
            e.Property(x => x.ReferenciaPasarela).HasMaxLength(100);
            e.Property(x => x.UrlParaPagar).HasMaxLength(500);
            e.Property(x => x.MotivoFallo).HasMaxLength(300);

            // CC-04, R-18: la clave de idempotencia es unica y por eso el doble envio del
            // mismo formulario no puede producir dos cobros.
            e.HasIndex(x => x.ClaveIdempotencia).IsUnique()
                .HasDatabaseName("ux_intento_pago_clave");
            e.HasIndex(x => new { x.PerfilPrestadorId, x.CreadoEn });

            // Los tres montos tienen que contar la misma historia. Sin esto, un intento
            // podria quedar con descuento mayor que el precio, o con un total que no es la
            // resta de los otros dos, y nadie se enteraria hasta mirar la factura.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_intento_pago_montos",
                "monto_bruto >= 0 AND monto_descuento >= 0 "
                + "AND monto_descuento <= monto_bruto AND monto = monto_bruto - monto_descuento"));

            // Descuento sin cupon, o cupon sin descuento, son dos estados imposibles: el
            // descuento SOLO existe porque hay un cupon detras, y un cupon de 0 % no se
            // guarda (el porcentaje tiene su propio CHECK en cupones).
            e.ToTable(t => t.HasCheckConstraint(
                "ck_intento_pago_cupon",
                "(codigo_cupon IS NULL AND monto_descuento = 0) "
                + "OR (codigo_cupon IS NOT NULL AND monto_descuento > 0)"));

            e.HasOne(x => x.Suscripcion).WithMany()
                .HasForeignKey(x => x.SuscripcionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Plan).WithMany().HasForeignKey(x => x.PlanId);
        });

        b.Entity<Cupon>(e =>
        {
            e.HasKey(x => x.Codigo);
            e.Property(x => x.Codigo).HasMaxLength(30);
            e.Property(x => x.Descripcion).HasMaxLength(200);

            // 1..100. Un cupon del 0 % no descuenta nada y uno de mas de 100 regalaria
            // dinero; los dos son errores de quien crea el cupon, no desenlaces posibles.
            e.ToTable(t => t.HasCheckConstraint(
                "ck_cupon_porcentaje",
                "porcentaje_descuento > 0 AND porcentaje_descuento <= 100"));

            // El cupon del lanzamiento, sembrado con el esquema como los planes: 30 % sobre
            // el primer mes PAGADO (decision de Pablo, 13-nov-2026; el 12-nov habia dicho
            // 20 % y lo subio). Sobre el mensual de 7990 son 2397 y el total queda en 5593;
            // sobre el fundador congelado de 5990 son 1797 y el total 4193.
            //
            // El codigo dice el porcentaje a proposito: un LANZAMIENTO20 que descontara 30
            // seria una trampa para quien lea esta fila en seis meses.
            //
            // La FECHA es la unica cosa de esta fila que Pablo todavia no confirmo. Se puso
            // al 31 de marzo de 2027 para que el cupon exista y el flujo se pueda usar;
            // cambiarla es un UPDATE de una celda, no una migracion.
            e.HasData(new Cupon
            {
                Codigo = "LANZAMIENTO30",
                Descripcion = "30 % de descuento sobre el primer mes pagado.",
                PorcentajeDescuento = 30,
                VenceEn = new DateTime(2027, 3, 31, 23, 59, 59, DateTimeKind.Utc),
                Activo = true,
            });
        });

        b.Entity<CanjeDeCupon>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.CodigoCupon).HasMaxLength(30).IsRequired();

            // Un cupon por cuenta y para siempre. Sobre el PERFIL y no sobre la pareja
            // (cupon, perfil): el descuento es del primer mes que se paga, que ocurre una
            // sola vez en la vida de la cuenta, y la pareja permitiria encadenar codigos el
            // dia que haya dos.
            e.HasIndex(x => x.PerfilPrestadorId).IsUnique()
                .HasDatabaseName("ux_canje_cupon_perfil");

            // Un pago lleva un canje como maximo: dos descuentos sobre el mismo cobro no
            // son nada que se pueda explicar en una factura.
            e.HasIndex(x => x.PagoId).IsUnique().HasDatabaseName("ux_canje_cupon_pago");

            e.HasOne(x => x.Cupon).WithMany().HasForeignKey(x => x.CodigoCupon);
            e.HasOne(x => x.Pago).WithMany().HasForeignKey(x => x.PagoId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne<PerfilPrestador>().WithMany().HasForeignKey(x => x.PerfilPrestadorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CupoFundador>(e =>
        {
            e.HasKey(x => x.Numero);
            e.Property(x => x.Numero).ValueGeneratedNever();
            // Un perfil, un cupo: la base misma lo impide con el indice parcial
            // (los nulos no cuentan, asi que todos los libres pueden ser nulos).
            e.HasIndex(x => x.PerfilPrestadorId).IsUnique()
                .HasFilter("perfil_prestador_id IS NOT NULL")
                .HasDatabaseName("ux_cupo_fundador_perfil");
            // Si el perfil se borra, el cupo vuelve a quedar libre: SetNull, no cascade.
            e.HasOne(x => x.PerfilPrestador).WithMany()
                .HasForeignKey(x => x.PerfilPrestadorId).OnDelete(DeleteBehavior.SetNull);
            // Exactamente 50 cupos, sembrados con el esquema como los planes de TBL-29.
            // La tabla es chica a proposito: el trabajo diario que libera reservas
            // vencidas hace un seq scan de 50 filas y no necesita indice.
            e.HasData(
                    new CupoFundador { Numero = 1 },
                    new CupoFundador { Numero = 2 },
                    new CupoFundador { Numero = 3 },
                    new CupoFundador { Numero = 4 },
                    new CupoFundador { Numero = 5 },
                    new CupoFundador { Numero = 6 },
                    new CupoFundador { Numero = 7 },
                    new CupoFundador { Numero = 8 },
                    new CupoFundador { Numero = 9 },
                    new CupoFundador { Numero = 10 },
                    new CupoFundador { Numero = 11 },
                    new CupoFundador { Numero = 12 },
                    new CupoFundador { Numero = 13 },
                    new CupoFundador { Numero = 14 },
                    new CupoFundador { Numero = 15 },
                    new CupoFundador { Numero = 16 },
                    new CupoFundador { Numero = 17 },
                    new CupoFundador { Numero = 18 },
                    new CupoFundador { Numero = 19 },
                    new CupoFundador { Numero = 20 },
                    new CupoFundador { Numero = 21 },
                    new CupoFundador { Numero = 22 },
                    new CupoFundador { Numero = 23 },
                    new CupoFundador { Numero = 24 },
                    new CupoFundador { Numero = 25 },
                    new CupoFundador { Numero = 26 },
                    new CupoFundador { Numero = 27 },
                    new CupoFundador { Numero = 28 },
                    new CupoFundador { Numero = 29 },
                    new CupoFundador { Numero = 30 },
                    new CupoFundador { Numero = 31 },
                    new CupoFundador { Numero = 32 },
                    new CupoFundador { Numero = 33 },
                    new CupoFundador { Numero = 34 },
                    new CupoFundador { Numero = 35 },
                    new CupoFundador { Numero = 36 },
                    new CupoFundador { Numero = 37 },
                    new CupoFundador { Numero = 38 },
                    new CupoFundador { Numero = 39 },
                    new CupoFundador { Numero = 40 },
                    new CupoFundador { Numero = 41 },
                    new CupoFundador { Numero = 42 },
                    new CupoFundador { Numero = 43 },
                    new CupoFundador { Numero = 44 },
                    new CupoFundador { Numero = 45 },
                    new CupoFundador { Numero = 46 },
                    new CupoFundador { Numero = 47 },
                    new CupoFundador { Numero = 48 },
                    new CupoFundador { Numero = 49 },
                    new CupoFundador { Numero = 50 });
        });
    }
}
