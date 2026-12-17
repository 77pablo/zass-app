namespace Zass.Aplicacion.Comun;

/// <summary>
/// Las direcciones de contacto que se muestran a las personas (mensajes de la API y correos). Un
/// solo lugar para cada una: si cambia, cambia en todos los textos que la usan.
/// </summary>
public static class ContactoZass
{
    /// <summary>
    /// Reclamos sobre datos personales, entre ellos el RUT registrado por otra persona (auditoría
    /// 17-dic-2026, hallazgo 3; decisión de Pablo). Lo usan el registro, ES-2 y el correo de API-92.
    /// </summary>
    public const string CorreoPrivacidad = "privacidad@zass.cl";
}
