using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>
/// El buzón de contactos (TBL-21). **Es un puerto de salida, no el repositorio de MOD-11.**
///
/// TBL-21 es tabla propia de MOD-11 Reseñas, y `MOD-06 → MOD-11` está prohibido
/// (dependencias-entre-modulos.md, sección 5): sería un ciclo. Pero el paso 11 de CU-12 exige
/// dejar el registro de contacto **dentro de la misma transacción** que crea la cita, porque
/// es la única puerta a la elegibilidad de reseña y perderlo la perdería en silencio.
///
/// Se resuelve igual que TBL-27: <see cref="INotificaciones"/> deja avisos en la tabla de
/// MOD-07 sin que nadie dependa de MOD-07. Esto es lo mismo, de salida y de una sola
/// dirección: quien escribe no sabe quién lee, y MOD-11 sigue sin conocer la tabla `cita`
/// (pregunta por <c>IServicioAgenda.CitaRealizadaAsync</c>, sección 4.1).
/// </summary>
public interface IContactos
{
    void Registrar(Contacto contacto);
}
