namespace Zass.Dominio.Identidad;

/// <summary>
/// Las dos formas de un correo que usa ZASS!. Viven en el dominio (y no solo en
/// <c>Zass.Aplicacion.Comun.Texto</c>, que delega aqui) para que <see cref="Usuario"/> pueda fijar su
/// <see cref="Usuario.CorreoCanonico"/> cada vez que cambia el correo, sin que nadie tenga que
/// acordarse (auditoria 17-dic-2026, hallazgo 2).
///
/// <para>
/// OJO: la migracion 20261218*_CorreoCanonicoUnico replica <see cref="Canonico"/> en SQL para
/// rellenar las cuentas que ya existian (<c>SqlCorreoCanonico</c>). Si esta regla cambia, las filas
/// viejas quedan con el canonico anterior: hace falta una migracion nueva que las recalcule, y la
/// prueba MigracionCorreoCanonicoPruebas lo hace notar.
/// </para>
/// </summary>
public static class Correos
{
    /// <summary>RN-S1-01. Minusculas y sin espacios: la forma en que se guarda y con que se entra.</summary>
    public static string Normalizar(string correo) => correo.Trim().ToLowerInvariant();

    /// <summary>
    /// La BANDEJA a la que llega un correo, para decidir si dos cuentas son de la misma persona.
    /// Quita la subdireccion («+algo»), que casi todos los proveedores entregan en la misma casilla,
    /// y en Gmail ademas los puntos y el dominio googlemail.com, que Gmail ignora. Fuera de Gmail un
    /// punto SI distingue casillas (pablo.e@ y pabloe@ de una empresa), asi que ahi no se toca.
    /// </summary>
    public static string Canonico(string correo)
    {
        var limpio = Normalizar(correo);
        var arroba = limpio.LastIndexOf('@');
        if (arroba <= 0) return limpio;

        var local = limpio[..arroba];
        var dominio = limpio[(arroba + 1)..];

        var mas = local.IndexOf('+');
        if (mas > 0) local = local[..mas];

        if (dominio is "gmail.com" or "googlemail.com")
        {
            local = local.Replace(".", "", StringComparison.Ordinal);
            dominio = "gmail.com";
        }

        return $"{local}@{dominio}";
    }
}
