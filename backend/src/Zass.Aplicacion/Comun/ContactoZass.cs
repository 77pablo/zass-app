namespace Zass.Aplicacion.Comun;

/// <summary>
/// Las direcciones de contacto que se muestran a las personas (mensajes de la API y correos). Un
/// solo lugar para cada una: si cambia, cambia en todos los textos que la usan.
/// </summary>
public static class ContactoZass
{
    /// <summary>
    /// Reclamos sobre datos personales, entre ellos el RUT registrado por otra persona (auditoría
    /// 17-dic-2026, hallazgo 3; decisión de Pablo, 17-dic). Lo usan el registro, ES-2 y el correo de API-92.
    /// Es el MISMO de las páginas legales del frontend (`CORREO_PRIVACIDAD` en `paginas/legal.ts`):
    /// si cambia uno, cambia el otro.
    /// </summary>
    public const string CorreoPrivacidad = "somoszaschile@gmail.com";
}
