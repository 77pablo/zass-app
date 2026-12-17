using Zass.Dominio.Comun;

namespace Zass.Aplicacion.Puertos;

/// <summary>
/// Quién es el titular de una cuenta, para cotejarlo con un documento: el tipo, el RUT normalizado
/// («12345678-K», nulo en cuentas antiguas) y la razón social si es empresa. Lo lee MOD-01 y lo
/// entrega por <c>IServicioIdentidad</c> (auditoría 17-dic-2026, hallazgo 3).
/// </summary>
public sealed record TitularDeCuenta(Guid UsuarioId, TipoCuenta Tipo, string? Rut, string? RazonSocial);
