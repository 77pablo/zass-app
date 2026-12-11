using System.Text.RegularExpressions;
using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Suscripciones;

/// <summary>Un cupon tal como lo ve el panel interno (API-89).</summary>
public sealed record CuponInternoDto(
    string Codigo, string? Descripcion, int Porcentaje, DateTime VenceEn, bool Activo, bool Vigente);

/// <summary>API-90. <c>VenceEn</c> es obligatoria: la columna no admite nulos (TBL-34).</summary>
public sealed record CrearCuponCmd(string? Codigo, int Porcentaje, DateTime? VenceEn, string? Descripcion);

public interface IServicioCuponesInternos
{
    Task<IReadOnlyList<CuponInternoDto>> ListarAsync(CancellationToken ct = default);

    Task<Resultado<CuponInternoDto>> CrearAsync(
        CrearCuponCmd cmd, Guid actorId, string? ip, CancellationToken ct = default);

    Task<Resultado<CuponInternoDto>> CambiarActivoAsync(
        string codigo, bool activo, Guid actorId, string? ip, CancellationToken ct = default);
}

/// <summary>
/// JQ-28. Administrar cupones desde el panel interno: listar, crear y activar o desactivar.
/// Nunca se borra uno (trazabilidad de los canjes que lo usaron).
///
/// No toca el canje ni el cobro: quien decide si un cupon sirve al pagar sigue siendo
/// <c>ServicioCobros</c> con <see cref="Cupon.Sirve"/>. Aqui solo se escribe la fila.
///
/// Sin limite de usos: la entidad no lo tiene, y agregarlo es una migracion (pendiente de
/// decision, ver el PR de JQ-28).
/// </summary>
public sealed partial class ServicioCuponesInternos : IServicioCuponesInternos
{
    public const int PorcentajeMinimo = 1;
    public const int PorcentajeMaximo = 100;
    public const int DescripcionMaxima = 200;

    private readonly IRepositorioCupones _repo;
    private readonly IUnidadDeTrabajo _trabajo;
    private readonly IRelojSistema _reloj;
    private readonly IAuditor _auditor;

    public ServicioCuponesInternos(
        IRepositorioCupones repo, IUnidadDeTrabajo trabajo, IRelojSistema reloj, IAuditor auditor)
    {
        _repo = repo;
        _trabajo = trabajo;
        _reloj = reloj;
        _auditor = auditor;
    }

    // Letras sin tilde y digitos, de 3 a 30 (la columna es varchar(30)). Sin espacios: es lo
    // que la persona escribe al pagar, y se compara en mayusculas.
    [GeneratedRegex("^[A-Z0-9]{3,30}$")]
    private static partial Regex FormaDelCodigo();

    public static string Normalizar(string? codigo) => (codigo ?? "").Trim().ToUpperInvariant();

    public async Task<IReadOnlyList<CuponInternoDto>> ListarAsync(CancellationToken ct = default)
    {
        var ahora = _reloj.Ahora;
        var cupones = await _repo.ListarAsync(ct);
        return cupones.Select(c => ADto(c, ahora)).ToList();
    }

    public async Task<Resultado<CuponInternoDto>> CrearAsync(
        CrearCuponCmd cmd, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var ahora = _reloj.Ahora;
        var codigo = Normalizar(cmd.Codigo);

        if (!FormaDelCodigo().IsMatch(codigo))
            return Resultado.Falla<CuponInternoDto>(Fallas.Validacion,
                "El código debe tener de 3 a 30 letras o números, sin espacios ni tildes.");

        // 1..100: lo mismo que ck_cupon_porcentaje, pero dicho antes de llegar a la base.
        if (cmd.Porcentaje < PorcentajeMinimo || cmd.Porcentaje > PorcentajeMaximo)
            return Resultado.Falla<CuponInternoDto>(Fallas.Validacion,
                "El porcentaje de descuento debe estar entre 1 y 100.");

        if (cmd.VenceEn is null)
            return Resultado.Falla<CuponInternoDto>(Fallas.Validacion,
                "Falta la fecha de vencimiento.");

        var vence = DateTime.SpecifyKind(cmd.VenceEn.Value.ToUniversalTime(), DateTimeKind.Utc);
        if (vence <= ahora)
            return Resultado.Falla<CuponInternoDto>(Fallas.Validacion,
                "La fecha de vencimiento tiene que ser posterior a hoy.");

        var descripcion = string.IsNullOrWhiteSpace(cmd.Descripcion) ? null : cmd.Descripcion.Trim();
        if (descripcion is { Length: > DescripcionMaxima })
            return Resultado.Falla<CuponInternoDto>(Fallas.Validacion,
                "La descripción puede tener hasta 200 caracteres.");

        if (await _repo.PorCodigoAsync(codigo, ct) is not null)
            return Resultado.Falla<CuponInternoDto>(Fallas.Conflicto,
                "Ya existe un cupón con ese código.");

        var cupon = new Cupon
        {
            Codigo = codigo,
            Descripcion = descripcion,
            PorcentajeDescuento = (short)cmd.Porcentaje,
            VenceEn = vence,
            Activo = true,
        };
        _repo.Agregar(cupon);

        // El codigo es la clave del cupon y no es un Guid: va en el contexto, y la entrada se
        // encuentra en API-61 por el actor.
        _auditor.Registrar(Auditar.Entrada(
            "crear_cupon", "cupon", null, ahora, actorId: actorId,
            contexto: new { codigo, porcentaje = cmd.Porcentaje, venceEn = vence }, ip: ip));

        await _trabajo.GuardarAsync(ct);
        return Resultado.Ok(ADto(cupon, ahora));
    }

    public async Task<Resultado<CuponInternoDto>> CambiarActivoAsync(
        string codigo, bool activo, Guid actorId, string? ip, CancellationToken ct = default)
    {
        var ahora = _reloj.Ahora;
        var cupon = await _repo.PorCodigoAsync(Normalizar(codigo), ct);
        if (cupon is null)
            return Resultado.Falla<CuponInternoDto>(Fallas.NoEncontrado, "Ese cupón no existe.");

        // Pedir lo que ya esta no cambia nada ni deja rastro: un doble clic no ensucia la auditoria.
        if (cupon.Activo == activo)
            return Resultado.Ok(ADto(cupon, ahora));

        cupon.Activo = activo;
        _auditor.Registrar(Auditar.Entrada(
            activo ? "activar_cupon" : "desactivar_cupon", "cupon", null, ahora, actorId: actorId,
            contexto: new { codigo = cupon.Codigo }, ip: ip));

        await _trabajo.GuardarAsync(ct);
        return Resultado.Ok(ADto(cupon, ahora));
    }

    private static CuponInternoDto ADto(Cupon c, DateTime ahora) =>
        new(c.Codigo, c.Descripcion, c.PorcentajeDescuento, c.VenceEn, c.Activo, c.Sirve(ahora));
}
