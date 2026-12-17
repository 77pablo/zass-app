using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Zass.Aplicacion.Comun;

public static class Texto
{
    /// <summary>RN-S1-01. Un solo lugar normaliza el correo: minusculas y sin espacios.</summary>
    public static string NormalizarCorreo(string correo) => correo.Trim().ToLowerInvariant();

    /// <summary>
    /// La BANDEJA a la que llega un correo, para decidir si dos cuentas son de la misma persona
    /// (auditoria del 17-dic-2026, hallazgo 2). No reemplaza a <see cref="NormalizarCorreo"/>:
    /// el correo se sigue guardando como la persona lo escribio, y con el se entra.
    ///
    /// <para>
    /// Quita la subdireccion («+algo»), que casi todos los proveedores entregan en la misma
    /// casilla, y en Gmail ademas los puntos y el dominio googlemail.com, que Gmail ignora. Fuera
    /// de Gmail un punto SI distingue casillas (pablo.e@ y pabloe@ de una empresa), asi que ahi
    /// no se toca.
    /// </para>
    /// </summary>
    public static string CorreoCanonico(string correo)
    {
        var limpio = NormalizarCorreo(correo);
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

    /// <summary>
    /// Clave con la que se decide si dos nombres de servicio son el mismo: sin tildes,
    /// en minusculas y con los espacios comprimidos.
    ///
    /// Existe porque la comparacion NO puede quedar en manos de la base. El cluster
    /// local se creo con locale C, y ahi <c>lower()</c> solo plega ASCII: lower('Ó')
    /// sigue siendo 'Ó', asi que un indice unico sobre lower(nombre) dejaba entrar
    /// "TASACION COMERCIAL" junto a "Tasacion comercial". Con esta columna la igualdad
    /// es exacta y no depende del locale del servidor (Render / Neon, locale C).
    ///
    /// De paso resuelve las tildes: "tasacion" escrito a mano encuentra "Tasación".
    /// </summary>
    public static string ClaveDeNombre(string texto)
    {
        var sinTildes = new string(texto.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray()).Normalize(NormalizationForm.FormC);

        return Regex.Replace(sinTildes, @"\s+", " ").Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Slugs que una ficha no puede llevar porque hay una ruta literal con ese nombre al mismo
    /// nivel que <c>/prestadores/{slug}</c>, y la literal gana en el enrutador de ASP.NET.
    ///
    /// Hoy es una sola: «mapa», por <c>GET /api/prestadores/mapa</c> (API-64, el sitemap). Un
    /// prestador llamado «Mapa» tendria una ficha inalcanzable por la API. La lista es corta a
    /// proposito: solo entran segmentos literales que existen de verdad en el enrutador. Las rutas
    /// del frontend (/buscar, /planes...) son hermanas de /prestadores, no de {slug}, asi que no
    /// chocan.
    /// </summary>
    public static readonly IReadOnlySet<string> SlugsReservados =
        new HashSet<string>(StringComparer.Ordinal) { "mapa" };

    /// <summary>true si el slug ya normalizado choca con una ruta literal. Ver <see cref="SlugsReservados"/>.</summary>
    public static bool EsSlugReservado(string slug) => SlugsReservados.Contains(slug);

    /// <summary>
    /// Slug para la ficha publica (API-05 /prestadores/{slug}). Sin tildes, sin enes, sin
    /// signos: lo que sobreviva a una URL y a un QR impreso en una tarjeta.
    /// </summary>
    public static string Slug(string texto)
    {
        var sinTildes = new string(texto.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .ToArray()).Normalize(NormalizationForm.FormC);

        var limpio = Regex.Replace(sinTildes.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        return limpio.Length == 0 ? "prestador" : limpio[..Math.Min(limpio.Length, 100)];
    }
}
