using Microsoft.EntityFrameworkCore;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;

namespace Zass.Infraestructura.Datos.Repositorios;

/// <summary>
/// Una transaccion por caso de uso. El contexto acumula los cambios y aqui se confirman.
/// </summary>
public sealed class UnidadDeTrabajoEfCore : IUnidadDeTrabajo
{
    private readonly ZassDbContext _ctx;
    public UnidadDeTrabajoEfCore(ZassDbContext ctx) => _ctx = ctx;

    public Task<int> GuardarAsync(CancellationToken ct = default) => _ctx.SaveChangesAsync(ct);

    /// <summary>
    /// La transaccion explicita que CC-01 necesita. Si ya hay una abierta se reutiliza, sin
    /// confirmarla ni deshacerla: quien la abrio decide. Eso es lo que permite que las
    /// pruebas de integracion envuelvan todo en una transaccion que luego se deshace.
    /// </summary>
    public async Task<T> EnTransaccionAsync<T>(
        Func<CancellationToken, Task<T>> cuerpo, CancellationToken ct = default)
    {
        if (_ctx.Database.CurrentTransaction is not null) return await cuerpo(ct);

        await using var tx = await _ctx.Database.BeginTransactionAsync(ct);
        var r = await cuerpo(ct);
        await tx.CommitAsync(ct);
        return r;
    }
}

public sealed class RepositorioUsuariosEfCore : IRepositorioUsuarios
{
    private readonly ZassDbContext _ctx;
    public RepositorioUsuariosEfCore(ZassDbContext ctx) => _ctx = ctx;

    /// <summary>
    /// Los roles van siempre incluidos: Usuario.TieneRol los recorre, y sin ellos
    /// devolveria falso en silencio en vez de fallar. Un bug de autorizacion que no
    /// avisa es peor que una consulta de mas.
    /// </summary>
    private IQueryable<Usuario> ConRoles() =>
        _ctx.Usuarios.Include(u => u.Roles).ThenInclude(r => r.Rol);

    public Task<SelloDeCuenta?> SelloDeAsync(Guid id, CancellationToken ct = default) =>
        _ctx.Usuarios.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new SelloDeCuenta(u.SelloSeguridad, u.Estado))
            .FirstOrDefaultAsync(ct);

    public Task<Usuario?> PorIdAsync(Guid id, CancellationToken ct = default) =>
        ConRoles().FirstOrDefaultAsync(u => u.Id == id, ct);

    /// <summary>
    /// La columna es `citext`, asi que la igualdad ya es insensible a mayusculas en la
    /// base. Se normaliza igual antes de llegar aqui (RN-S1-01), para que el dato
    /// guardado y el consultado coincidan sin depender del tipo de la columna.
    /// </summary>
    public Task<Usuario?> PorCorreoAsync(string correo, CancellationToken ct = default) =>
        ConRoles().FirstOrDefaultAsync(u => u.Correo == correo, ct);

    public Task<Usuario?> PorTokenVerificacionAsync(string hashToken, CancellationToken ct = default) =>
        ConRoles().FirstOrDefaultAsync(u => u.TokenVerificacion == hashToken, ct);

    public Task<Usuario?> PorTokenRecuperacionAsync(string hashToken, CancellationToken ct = default) =>
        ConRoles().FirstOrDefaultAsync(u => u.TokenRecuperacion == hashToken, ct);

    public Task<bool> ExisteCorreoAsync(string correo, CancellationToken ct = default) =>
        _ctx.Usuarios.AnyAsync(u => u.Correo == correo, ct);

    public Task<Usuario?> PorCorreoCanonicoAsync(string correoCanonico, CancellationToken ct = default) =>
        ConRoles().FirstOrDefaultAsync(u => u.CorreoCanonico == correoCanonico, ct);

    public Task<bool> ExisteRutAsync(string rut, CancellationToken ct = default) =>
        _ctx.Usuarios.AnyAsync(u => u.Rut == rut, ct);

    public Task<Usuario?> PorRutAsync(string rut, CancellationToken ct = default) =>
        _ctx.Usuarios.FirstOrDefaultAsync(u => u.Rut == rut, ct);

    public async Task<IReadOnlyList<TitularDeCuenta>> TitularesAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        if (ids.Count == 0) return Array.Empty<TitularDeCuenta>();
        return await _ctx.Usuarios.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new TitularDeCuenta(u.Id, u.Tipo, u.Rut, u.RazonSocial))
            .ToListAsync(ct);
    }

    public Task<Rol?> RolPorCodigoAsync(string codigo, CancellationToken ct = default) =>
        _ctx.Roles.FirstOrDefaultAsync(r => r.Codigo == codigo, ct);

    public void Agregar(Usuario usuario) => _ctx.Usuarios.Add(usuario);

    /// <summary>
    /// Un solo UPDATE: Postgres toma el candado de la fila y, si otro intento la cambio
    /// mientras esperaba, vuelve a evaluar el WHERE y los CASE con la fila nueva. Por eso
    /// diez intentos simultaneos cuentan diez y solo uno dispara el bloqueo. Los dos CASE ven
    /// el valor VIEJO de intentos_fallidos (asi es un UPDATE en SQL), y el RETURNING el nuevo:
    /// cero solo cuando este intento bloqueo, porque un fallo que no bloquea deja 1 o mas.
    /// </summary>
    public async Task<bool> SumarIntentoFallidoAsync(
        Guid usuarioId, DateTime ahora, int intentosParaBloquear, DateTime bloqueadaHasta,
        CancellationToken ct = default)
    {
        var filas = await _ctx.Database.SqlQuery<bool>($"""
            UPDATE usuarios
               SET intentos_fallidos = CASE WHEN intentos_fallidos + 1 >= {intentosParaBloquear}
                                            THEN 0 ELSE intentos_fallidos + 1 END,
                   bloqueada_hasta   = CASE WHEN intentos_fallidos + 1 >= {intentosParaBloquear}
                                            THEN {bloqueadaHasta} ELSE bloqueada_hasta END
             WHERE id = {usuarioId}
               AND (bloqueada_hasta IS NULL OR bloqueada_hasta <= {ahora})
            RETURNING intentos_fallidos = 0 AS "Value"
            """).ToListAsync(ct);
        return filas.Count == 1 && filas[0];
    }

    public async Task<bool> ReiniciarIntentosSiNoBloqueadaAsync(
        Guid usuarioId, DateTime ahora, CancellationToken ct = default) =>
        await _ctx.Usuarios
            .Where(u => u.Id == usuarioId && (u.BloqueadaHasta == null || u.BloqueadaHasta <= ahora))
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.IntentosFallidos, 0)
                .SetProperty(u => u.BloqueadaHasta, (DateTime?)null)
                .SetProperty(u => u.MfaFallosSeguidos, 0)
                .SetProperty(u => u.MfaBloqueosSeguidos, 0), ct) == 1;

    /// <summary>
    /// Auditoria 17-dic-2026, hallazgo 4. Un solo UPDATE, como <see cref="SumarIntentoFallidoAsync"/>:
    /// Postgres toma el candado de la fila y, si otro fallo la cambio mientras esperaba, vuelve a
    /// evaluar el WHERE y los CASE con la fila nueva. Cinco fallos simultaneos cuentan cinco y solo
    /// uno bloquea; los que llegan despues del bloqueo no cuentan (el WHERE ya no los deja).
    /// Los CASE ven los valores VIEJOS: la duracion sale del nivel de escalada ANTES de este bloqueo
    /// (15 · 2^0 el primero). El exponente se acota en 20 para que el desplazamiento no se desborde;
    /// el tope lo deja en 24 h mucho antes. El fin del bloqueo se devuelve desde un CTE para que solo
    /// el fallo que bloqueo traiga una fila.
    /// </summary>
    public async Task<DateTime?> SumarFalloDelSegundoPasoAsync(
        Guid usuarioId, DateTime ahora, int fallosParaBloquear, TimeSpan primerBloqueo, TimeSpan tope,
        CancellationToken ct = default)
    {
        var primerosMinutos = (long)primerBloqueo.TotalMinutes;
        var topeMinutos = (long)tope.TotalMinutes;
        var filas = await _ctx.Database.SqlQuery<DateTime>($"""
            WITH fallo AS (
                UPDATE usuarios
                   SET mfa_fallos_seguidos   = CASE WHEN mfa_fallos_seguidos + 1 >= {fallosParaBloquear}
                                                    THEN 0 ELSE mfa_fallos_seguidos + 1 END,
                       mfa_bloqueos_seguidos = CASE WHEN mfa_fallos_seguidos + 1 >= {fallosParaBloquear}
                                                    THEN mfa_bloqueos_seguidos + 1 ELSE mfa_bloqueos_seguidos END,
                       bloqueada_hasta       = CASE WHEN mfa_fallos_seguidos + 1 >= {fallosParaBloquear}
                                                    THEN {ahora} + make_interval(mins => LEAST(
                                                             {primerosMinutos}::bigint << LEAST(mfa_bloqueos_seguidos, 20),
                                                             {topeMinutos}::bigint)::int)
                                                    ELSE bloqueada_hasta END
                 WHERE id = {usuarioId}
                   AND (bloqueada_hasta IS NULL OR bloqueada_hasta <= {ahora})
                RETURNING mfa_fallos_seguidos, bloqueada_hasta
            )
            SELECT bloqueada_hasta AS "Value" FROM fallo WHERE mfa_fallos_seguidos = 0
            """).ToListAsync(ct);
        return filas.Count == 1 ? filas[0] : null;
    }

    public Task<Usuario?> PorDesafioMfaAsync(string hashDesafio, CancellationToken ct = default) =>
        ConRoles().FirstOrDefaultAsync(u => u.MfaDesafioHash == hashDesafio, ct);

    public Task<Usuario?> PorRevocacionMfaAsync(string hashRevocacion, CancellationToken ct = default) =>
        ConRoles().FirstOrDefaultAsync(u => u.MfaRevocacionHash == hashRevocacion, ct);

    // Las tres siguientes son UNA sentencia cada una: la condicion y el cambio van juntos, y dos
    // peticiones simultaneas con el mismo codigo no pueden ganar las dos (solo una fila cambia).
    public async Task<bool> GastarPasoTotpAsync(Guid usuarioId, long paso, CancellationToken ct = default) =>
        await _ctx.Usuarios
            .Where(u => u.Id == usuarioId && (u.MfaUltimoPaso == null || u.MfaUltimoPaso < paso))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.MfaUltimoPaso, (long?)paso), ct) == 1;

    public async Task<bool> GastarCodigoRespaldoAsync(
        Guid usuarioId, string hashCodigo, CancellationToken ct = default) =>
        await _ctx.Database.ExecuteSqlAsync($"""
            UPDATE usuarios
               SET mfa_codigos_respaldo = array_remove(mfa_codigos_respaldo, {hashCodigo})
             WHERE id = {usuarioId}
               AND {hashCodigo} = ANY(mfa_codigos_respaldo)
            """, ct) == 1;

    public async Task<bool> GastarDesafioMfaAsync(
        Guid usuarioId, string hashDesafio, DateTime ahora, CancellationToken ct = default) =>
        await _ctx.Usuarios
            .Where(u => u.Id == usuarioId && u.MfaDesafioHash == hashDesafio && u.MfaDesafioExpiraEn > ahora)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.MfaDesafioHash, (string?)null)
                .SetProperty(u => u.MfaDesafioExpiraEn, (DateTime?)null), ct) == 1;
}

public sealed class RepositorioSesionesEfCore : IRepositorioSesiones
{
    private readonly ZassDbContext _ctx;
    public RepositorioSesionesEfCore(ZassDbContext ctx) => _ctx = ctx;

    public Task<Sesion?> PorHashTokenAsync(string hashToken, CancellationToken ct = default) =>
        _ctx.Sesiones.FirstOrDefaultAsync(s => s.HashToken == hashToken, ct);

    /// <summary>
    /// El filtro de vigencia se escribe aqui en vez de llamar a Sesion.EstaVigente,
    /// porque ese metodo no se traduce a SQL y traeria la tabla entera a memoria.
    /// Si cambia la regla, cambian los dos: por eso la prueba de integracion compara
    /// este resultado con el del metodo del dominio.
    /// </summary>
    public Task<List<Sesion>> VigentesDeUsuarioAsync(
        Guid usuarioId, DateTime ahora, CancellationToken ct = default) =>
        _ctx.Sesiones
            .Where(s => s.UsuarioId == usuarioId && s.RevocadaEn == null && s.ExpiraEn > ahora)
            .ToListAsync(ct);

    public void Agregar(Sesion sesion) => _ctx.Sesiones.Add(sesion);
}

public sealed class RepositorioPerfilesEfCore : IRepositorioPerfiles
{
    private readonly ZassDbContext _ctx;
    public RepositorioPerfilesEfCore(ZassDbContext ctx) => _ctx = ctx;

    /// <summary>
    /// Servicios y cobertura vienen incluidos porque EstaCompleto() los necesita para
    /// decidir RN-S1-05. Sin ellos, publicar fallaria diciendo que falta un servicio
    /// que si existe.
    /// </summary>
    private IQueryable<PerfilPrestador> Completo() =>
        _ctx.PerfilesPrestador
            .Include(p => p.Servicios)
            .Include(p => p.Cobertura).ThenInclude(c => c.Zona);

    public Task<PerfilPrestador?> PrestadorDeUsuarioAsync(Guid usuarioId, CancellationToken ct = default) =>
        Completo().FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);

    public Task<PerfilPrestador?> PrestadorPorIdAsync(Guid id, CancellationToken ct = default) =>
        Completo().FirstOrDefaultAsync(p => p.Id == id, ct);

    public Task<PerfilPrestador?> PrestadorPorSlugAsync(string slug, CancellationToken ct = default) =>
        Completo().FirstOrDefaultAsync(p => p.Slug == slug, ct);

    public Task<bool> ExisteSlugAsync(string slug, CancellationToken ct = default) =>
        _ctx.PerfilesPrestador.AnyAsync(p => p.Slug == slug, ct);

    public Task<PerfilBuscador?> BuscadorDeUsuarioAsync(Guid usuarioId, CancellationToken ct = default) =>
        _ctx.PerfilesBuscador.FirstOrDefaultAsync(p => p.UsuarioId == usuarioId, ct);

    public void Agregar(PerfilPrestador perfil) => _ctx.PerfilesPrestador.Add(perfil);
    public void Agregar(PerfilBuscador perfil) => _ctx.PerfilesBuscador.Add(perfil);

    // Fotos de trabajos (T69)
    public async Task<int> ContarFotosDeTrabajoAsync(Guid perfilPrestadorId, CancellationToken ct = default) =>
        await _ctx.FotosDeTrabajo.CountAsync(f => f.PerfilPrestadorId == perfilPrestadorId, ct);

    public async Task<int> ObtenerSiguienteOrdenFotoTrabajoAsync(Guid perfilPrestadorId, CancellationToken ct = default)
    {
        var maxOrden = await _ctx.FotosDeTrabajo
            .Where(f => f.PerfilPrestadorId == perfilPrestadorId)
            .MaxAsync(f => (int?)f.Orden, ct);
        return (maxOrden ?? -1) + 1;
    }

    public void AgregarFotoTrabajo(FotoTrabajo foto) => _ctx.FotosDeTrabajo.Add(foto);

    public void EliminarFotoTrabajo(FotoTrabajo foto) => _ctx.FotosDeTrabajo.Remove(foto);

    public async Task<FotoTrabajo?> FotoTrabajoPorIdAsync(Guid id, CancellationToken ct = default) =>
        await _ctx.FotosDeTrabajo.FirstOrDefaultAsync(f => f.Id == id, ct);

    public async Task<List<FotoTrabajo>> FotosDeTrabajoDePerfilAsync(Guid perfilPrestadorId, CancellationToken ct = default) =>
        await _ctx.FotosDeTrabajo
            .Where(f => f.PerfilPrestadorId == perfilPrestadorId)
            .OrderBy(f => f.Orden).ThenBy(f => f.CreadaEn)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<FotoTrabajoPublicaDto>> FotosDeTrabajoParaFichaAsync(Guid perfilPrestadorId, CancellationToken ct = default)
    {
        var prefijo = TiposDeArchivo.CarpetaFotos.Length + 1;
        return await _ctx.FotosDeTrabajo
            .Where(f => f.PerfilPrestadorId == perfilPrestadorId)
            .OrderBy(f => f.Orden)
            .Select(f => new FotoTrabajoPublicaDto(TiposDeArchivo.RutaPublica + f.ClaveAlmacen.Substring(prefijo), f.Orden))
            .ToListAsync(ct);
    }
}

/// <summary>
/// TBL-27. Encolar no envia: deja la fila programada y el trabajo de fondo la despacha.
/// Asi un fallo del correo no voltea el caso de uso que lo origino.
/// </summary>
public sealed class ColaNotificacionesEfCore : INotificaciones
{
    private readonly ZassDbContext _ctx;
    public ColaNotificacionesEfCore(ZassDbContext ctx) => _ctx = ctx;

    public void Encolar(Notificacion aviso) => _ctx.Notificaciones.Add(aviso);

    public Task<bool> ExisteAsync(string claveIdempotencia, CancellationToken ct = default) =>
        _ctx.Notificaciones.AnyAsync(n => n.ClaveIdempotencia == claveIdempotencia, ct);

    public async Task<DateTime?> ProgramadaParaAsync(string claveIdempotencia, CancellationToken ct = default) =>
        await _ctx.Notificaciones.Where(n => n.ClaveIdempotencia == claveIdempotencia)
            .Select(n => (DateTime?)n.ProgramadaPara).FirstOrDefaultAsync(ct);

    /// <summary>
    /// ExecuteUpdate va directo a la base, pero por la conexion y la transaccion de este mismo
    /// contexto: si quien llama la deshace, la anulacion se deshace con ella.
    /// </summary>
    public Task<int> AnularRecordatoriosAsync(Guid citaId, CancellationToken ct = default) =>
        _ctx.Notificaciones
            .Where(n => n.CitaId == citaId && n.Estado == EstadoEnvio.Programada
                && (n.Tipo == TipoNotificacion.Recordatorio24h || n.Tipo == TipoNotificacion.Recordatorio2h))
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Estado, EstadoEnvio.Anulada), ct);

    public Task<Notificacion?> UltimoAsync(Guid destinatarioId, TipoNotificacion tipo, CancellationToken ct = default) =>
        _ctx.Notificaciones.AsNoTracking()
            .Where(n => n.DestinatarioId == destinatarioId && n.Tipo == tipo)
            .OrderByDescending(n => n.ProgramadaPara).ThenByDescending(n => n.Id)
            .FirstOrDefaultAsync(ct);

    /// <summary>
    /// <c>ON CONFLICT DO NOTHING</c> sobre el indice unico de la clave (R-18): si otra peticion
    /// encolo la misma clave un instante antes, esta no inserta nada y no lanza. Con
    /// <c>Add</c> + <c>SaveChanges</c> la segunda terminaria en un 23505 y en un 500.
    /// Va por la conexion de este contexto: si hay una transaccion abierta, queda dentro.
    /// </summary>
    public async Task<bool> EncolarSiNoExisteAsync(Notificacion aviso, CancellationToken ct = default)
    {
        var filas = await _ctx.Database.ExecuteSqlInterpolatedAsync($@"
            INSERT INTO notificaciones
                (id, destinatario_id, cita_id, tipo, canal, clave_idempotencia, estado,
                 asunto, cuerpo, programada_para, intentos)
            VALUES
                ({aviso.Id}, {aviso.DestinatarioId}, {aviso.CitaId}, {aviso.Tipo.ToString()},
                 {aviso.Canal.ToString()}, {aviso.ClaveIdempotencia}, {aviso.Estado.ToString()},
                 {aviso.Asunto}, {aviso.Cuerpo}, {aviso.ProgramadaPara}, {aviso.Intentos})
            ON CONFLICT (clave_idempotencia) DO NOTHING", ct);
        return filas == 1;
    }
}

/// <summary>TBL-28. Solo insercion.</summary>
public sealed class AuditorEfCore : IAuditor
{
    private readonly ZassDbContext _ctx;
    public AuditorEfCore(ZassDbContext ctx) => _ctx = ctx;

    public void Registrar(RegistroAuditoria entrada) => _ctx.Auditoria.Add(entrada);
}
