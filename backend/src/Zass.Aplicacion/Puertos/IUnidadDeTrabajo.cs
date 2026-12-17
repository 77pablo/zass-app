using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

public interface IUnidadDeTrabajo
{
    Task<int> GuardarAsync(CancellationToken ct = default);

    /// <summary>
    /// Corre el cuerpo dentro de UNA transaccion y la confirma solo si termina bien. Si
    /// lanza, se deshace todo: no puede quedar un bloque reservado sin cita, ni una cita sin
    /// bloque (postcondicion de fallo de CU-12).
    ///
    /// Existe porque CC-01 lo exige: el <c>SELECT ... FOR UPDATE</c> sobre el bloque solo
    /// sirve si el INSERT de la cita y el UPDATE del bloque viven en la misma transaccion que
    /// ese bloqueo. Con el <c>GuardarAsync</c> suelto, EF abriria una transaccion propia por
    /// cada SaveChanges y el bloqueo se habria liberado antes de insertar.
    ///
    /// Si ya hay una transaccion abierta (las pruebas de integracion abren una y la
    /// deshacen), se reutiliza en vez de anidar: PostgreSQL no anida transacciones.
    /// </summary>
    Task<T> EnTransaccionAsync<T>(
        Func<CancellationToken, Task<T>> cuerpo, CancellationToken ct = default);
}
