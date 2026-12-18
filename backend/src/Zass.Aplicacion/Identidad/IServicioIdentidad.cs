using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Identidad;

namespace Zass.Aplicacion.Identidad;

public sealed record UsuarioDto(
    Guid Id,
    string Correo,
    string Nombre,
    bool CorreoVerificado,
    EstadoCuenta Estado,
    string[] Roles,
    bool MfaActivo = false);

/// <summary>
/// API-05 - La ficha publica. Es el DTO que mas expone de todo el sistema, y por eso
/// lo que NO tiene importa mas que lo que tiene: ni direccion, ni latitud, ni longitud,
/// ni el correo de la cuenta. Solo los canales que el prestador marco como publicos.
/// </summary>
public sealed record PerfilPublicoDto(
    Guid Id,
    string Slug,
    string NombrePublico,
    string? Descripcion,
    string? UrlFoto,
    short? RubroId,
    string? ZonaPrincipal,
    string[] ZonasCubiertas,
    decimal? PromedioCalificacion,
    int TotalResenas,
    string? TelefonoPublico,
    string? CorreoPublico,
    string? Whatsapp,
    string? SitioWeb,
    DateTime? PublicadoEn);

/// <summary>
/// MOD-01 - Interfaz publica del modulo de Identidad.
///
/// Regla de propiedad de tabla-de-modulos.md: TBL-01 a TBL-06 son de MOD-01 y nadie mas
/// las consulta. Los otros modulos piden lo que necesitan por aqui. Esto es lo que
/// permitira, el dia que haga falta, separar un subsistema sin reescribirlo todo.
/// </summary>
public interface IServicioIdentidad
{
    Task<UsuarioDto?> ObtenerUsuarioAsync(Guid usuarioId, CancellationToken ct = default);

    Task<bool> TieneRolAsync(Guid usuarioId, string codigoRol, CancellationToken ct = default);

    Task<bool> PerfilPublicadoAsync(Guid perfilId, CancellationToken ct = default);

    /// <summary>
    /// RN-S2-09 y RN-S5-09: nadie verifica lo propio ni modera su propio reporte.
    /// </summary>
    Task<bool> EsMismaPersonaAsync(Guid usuarioA, Guid usuarioB, CancellationToken ct = default);

    Task<PerfilPublicoDto?> PerfilPublicoAsync(Guid perfilId, CancellationToken ct = default);

    Task<PerfilPublicoDto?> PerfilPublicoPorSlugAsync(string slug, CancellationToken ct = default);

    /// <summary>
    /// El id del perfil de prestador de esa cuenta, o nulo si no tiene.
    ///
    /// Lo necesita MOD-13: la suscripcion cuelga del perfil, no del usuario. Traducir
    /// de uno a otro es trabajo de este modulo, que es el dueno de la tabla; exponerlo
    /// aqui evita que suscripciones vaya a leerla por su cuenta.
    /// </summary>
    Task<Guid?> PerfilPrestadorIdAsync(Guid usuarioId, CancellationToken ct = default);

    /// <summary>
    /// El titular (tipo, RUT y razón social) de cada cuenta pedida, por id de usuario, en una sola
    /// consulta. Lo necesita MOD-02: el Verificador coteja el documento con el RUT de la cuenta
    /// dueña (auditoría 17-dic-2026, hallazgo 3). Las cuentas que no existen no vienen.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, TitularDeCuenta>> TitularesAsync(
        IReadOnlyCollection<Guid> usuarioIds, CancellationToken ct = default);
}

public sealed class ServicioIdentidad : IServicioIdentidad
{
    private readonly IRepositorioUsuarios _usuarios;
    private readonly IRepositorioPerfiles _perfiles;

    public ServicioIdentidad(IRepositorioUsuarios usuarios, IRepositorioPerfiles perfiles)
    {
        _usuarios = usuarios;
        _perfiles = perfiles;
    }

    public async Task<UsuarioDto?> ObtenerUsuarioAsync(Guid usuarioId, CancellationToken ct = default)
    {
        var usuario = await _usuarios.PorIdAsync(usuarioId, ct);
        return usuario is null ? null : new UsuarioDto(
            usuario.Id,
            usuario.Correo,
            usuario.Nombre,
            usuario.CorreoVerificado,
            usuario.Estado,
            usuario.Roles.Where(r => r.Rol is not null).Select(r => r.Rol!.Codigo).ToArray(),
            usuario.MfaActivo);
    }

    public async Task<bool> TieneRolAsync(
        Guid usuarioId, string codigoRol, CancellationToken ct = default)
    {
        var usuario = await _usuarios.PorIdAsync(usuarioId, ct);
        return usuario?.TieneRol(codigoRol) ?? false;
    }

    public async Task<bool> PerfilPublicadoAsync(Guid perfilId, CancellationToken ct = default)
    {
        var perfil = await _perfiles.PrestadorPorIdAsync(perfilId, ct);
        return perfil?.Estado == EstadoPerfil.Publicado;
    }

    /// <summary>
    /// Dos cuentas son de la misma persona si su correo llega a la misma BANDEJA
    /// (<see cref="Texto.CorreoCanonico"/>; decision de Pablo tras la auditoria del 17-dic-2026,
    /// hallazgo 2).
    ///
    /// <para>
    /// Lo que NO detecta, a sabiendas: dos bandejas distintas de la misma persona. El RUT unico
    /// no lo cierra, porque un RUT con digito verificador valido se puede inventar (el modulo 11
    /// atrapa errores de tipeo, no prueba que la persona exista). El telefono de la cuenta
    /// tampoco, mientras se guarde sin normalizar. Un falso negativo deja pasar un conflicto de
    /// interes; inventarse uno bloquearia a una persona real, por eso se amplia solo con un dato
    /// que lo pruebe.
    /// </para>
    /// </summary>
    public async Task<bool> EsMismaPersonaAsync(
        Guid usuarioA, Guid usuarioB, CancellationToken ct = default)
    {
        if (usuarioA == usuarioB) return true;

        var a = await _usuarios.PorIdAsync(usuarioA, ct);
        var b = await _usuarios.PorIdAsync(usuarioB, ct);
        if (a is null || b is null) return false;

        // Auditoria del 17-dic-2026, hallazgo 2: la misma BANDEJA es la misma persona. Con el
        // correo exacto, «pablo+2@gmail.com» o «p.ablo@gmail.com» pasaban por otra persona y un
        // prestador se reseñaba a si mismo desde una cuenta alias.
        return Texto.CorreoCanonico(a.Correo) == Texto.CorreoCanonico(b.Correo);
    }

    public async Task<PerfilPublicoDto?> PerfilPublicoAsync(
        Guid perfilId, CancellationToken ct = default) =>
        Publicar(await _perfiles.PrestadorPorIdAsync(perfilId, ct));

    public async Task<IReadOnlyDictionary<Guid, TitularDeCuenta>> TitularesAsync(
        IReadOnlyCollection<Guid> usuarioIds, CancellationToken ct = default)
    {
        if (usuarioIds.Count == 0) return new Dictionary<Guid, TitularDeCuenta>();
        var titulares = await _usuarios.TitularesAsync(usuarioIds, ct);
        return titulares.ToDictionary(t => t.UsuarioId);
    }

    public async Task<Guid?> PerfilPrestadorIdAsync(
        Guid usuarioId, CancellationToken ct = default)
    {
        var perfil = await _perfiles.PrestadorDeUsuarioAsync(usuarioId, ct);
        return perfil?.Id;
    }

    public async Task<PerfilPublicoDto?> PerfilPublicoPorSlugAsync(
        string slug, CancellationToken ct = default) =>
        Publicar(await _perfiles.PrestadorPorSlugAsync(slug, ct));

    /// <summary>
    /// Un perfil que no esta publicado no existe para el publico: se devuelve nulo, igual
    /// que si el slug fuera inventado. Distinguir "existe pero esta en borrador" de "no
    /// existe" permitiria sondear quien se dio de alta sin publicar.
    /// </summary>
    private static PerfilPublicoDto? Publicar(PerfilPrestador? perfil)
    {
        if (perfil is null || perfil.Estado != EstadoPerfil.Publicado) return null;

        return new PerfilPublicoDto(
            perfil.Id,
            perfil.Slug,
            perfil.NombrePublico,
            perfil.Descripcion,
            perfil.UrlFoto,
            perfil.RubroId,
            perfil.ZonaPrincipal()?.Zona?.Nombre,
            perfil.Cobertura.Where(c => c.Zona is not null).Select(c => c.Zona!.Nombre).ToArray(),
            perfil.PromedioVisible() ? perfil.PromedioCalificacion : null,   // RN-S5-11
            perfil.TotalResenas,
            perfil.TelefonoPublico,
            perfil.CorreoPublico,
            perfil.Whatsapp,
            perfil.SitioWeb,
            perfil.PublicadoEn);
    }
}
