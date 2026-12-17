using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>El buzon de avisos (TBL-27). Encolar no envia: el envio es trabajo de fondo.</summary>
public interface INotificaciones
{
    void Encolar(Notificacion aviso);

    /// <summary>JQ-3. Si ya hay un aviso con esa clave, en el estado que sea: una clave no se reusa.</summary>
    Task<bool> ExisteAsync(string claveIdempotencia, CancellationToken ct = default);

    /// <summary>
    /// JQ-16. Cuándo quedó programado el aviso con esa clave, o nulo si no existe. Sirve para
    /// esperar un plazo DESDE el aviso (no borrar un borrador al día siguiente de avisar).
    /// </summary>
    Task<DateTime?> ProgramadaParaAsync(string claveIdempotencia, CancellationToken ct = default);

    /// <summary>
    /// JQ-3. Anula los recordatorios de la cita que aun esperan en la cola. Corre dentro de la
    /// transaccion abierta (mismo contexto), asi que si el caso de uso se deshace, esto tambien.
    /// El que ya estaba tomado para enviar lo para el procesador, que vuelve a mirar la cita.
    /// </summary>
    Task<int> AnularRecordatoriosAsync(Guid citaId, CancellationToken ct = default);

    /// <summary>
    /// El ultimo aviso de ese tipo para esa persona, en el estado que sea, o nulo. Sirve para
    /// una espera entre avisos sin columna nueva: el momento del ultimo aviso ya esta en la cola.
    /// </summary>
    Task<Notificacion?> UltimoAsync(Guid destinatarioId, TipoNotificacion tipo, CancellationToken ct = default);

    /// <summary>
    /// Encola y guarda YA, por su cuenta y sin esperar al <c>GuardarAsync</c> del caso de uso, y
    /// solo si no hay otro aviso con la misma clave. Devuelve falso si ya habia uno. Existe para
    /// los avisos que dos peticiones simultaneas podrian encolar a la vez: el indice unico de la
    /// clave decide cual entra, y la otra no termina en una excepcion (un 500) sino en un falso.
    /// </summary>
    Task<bool> EncolarSiNoExisteAsync(Notificacion aviso, CancellationToken ct = default);
}
