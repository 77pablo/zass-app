using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

public interface IRepositorioUsuarios
{
    /// <summary>
    /// El sello de seguridad y el estado de la cuenta, o nulo si no existe. Una lectura por clave
    /// primaria que trae solo esas dos columnas (sin roles): la hace CADA peticion autenticada.
    /// </summary>
    Task<SelloDeCuenta?> SelloDeAsync(Guid id, CancellationToken ct = default);

    Task<Usuario?> PorIdAsync(Guid id, CancellationToken ct = default);
    Task<Usuario?> PorCorreoAsync(string correo, CancellationToken ct = default);
    Task<Usuario?> PorTokenVerificacionAsync(string hashToken, CancellationToken ct = default);
    Task<Usuario?> PorTokenRecuperacionAsync(string hashToken, CancellationToken ct = default);
    Task<bool> ExisteCorreoAsync(string correo, CancellationToken ct = default);
    /// <summary>
    /// La cuenta cuyo correo llega a esa bandeja (<c>Texto.CorreoCanonico</c>, ya calculado), o nulo.
    /// Auditoria 17-dic-2026, hallazgo 2: el registro decide por aqui si el correo «ya tiene cuenta».
    /// </summary>
    Task<Usuario?> PorCorreoCanonicoAsync(string correoCanonico, CancellationToken ct = default);
    /// <summary>El RUT ya normalizado («12345678-K»).</summary>
    Task<bool> ExisteRutAsync(string rut, CancellationToken ct = default);
    /// <summary>La cuenta que tiene ese RUT (ya normalizado), o nulo.</summary>
    Task<Usuario?> PorRutAsync(string rut, CancellationToken ct = default);

    /// <summary>
    /// El titular de cada cuenta pedida, en UNA consulta y sin roles (auditoría 17-dic-2026,
    /// hallazgo 3: la mesa del Verificador lo necesita por lote). Las que no existen no vienen.
    /// </summary>
    Task<IReadOnlyList<TitularDeCuenta>> TitularesAsync(
        IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
    Task<Rol?> RolPorCodigoAsync(string codigo, CancellationToken ct = default);
    void Agregar(Usuario usuario);

    /// <summary>
    /// Suma un intento fallido de entrar, en UNA sola sentencia atomica: dos intentos
    /// simultaneos no pueden leer el mismo valor y perder uno. Si la cuenta esta bloqueada
    /// (<c>bloqueada_hasta &gt; ahora</c>) no cuenta nada. Si este intento llega a
    /// <paramref name="intentosParaBloquear"/>, deja la cuenta bloqueada hasta
    /// <paramref name="bloqueadaHasta"/> y el contador en cero. Devuelve verdadero SOLO para
    /// el intento que disparo el bloqueo (uno por bloqueo). Con un id que no existe no hace
    /// nada, pero hace el mismo viaje a la base (para igualar tiempos).
    /// </summary>
    Task<bool> SumarIntentoFallidoAsync(
        Guid usuarioId, DateTime ahora, int intentosParaBloquear, DateTime bloqueadaHasta,
        CancellationToken ct = default);

    /// <summary>
    /// Pone el contador en cero tras entrar bien, solo si la cuenta NO esta bloqueada en ese
    /// instante. Devuelve falso si lo esta (el bloqueo pudo nacer despues de leer la cuenta).
    /// Tambien pone en cero los fallos y la escalada del segundo paso de MFA (auditoria
    /// 17-dic-2026, hallazgo 4): se llama al entrar bien, sea sin MFA o tras el segundo paso. La
    /// contraseña correcta sola, con MFA activo, NO la llama.
    /// </summary>
    Task<bool> ReiniciarIntentosSiNoBloqueadaAsync(Guid usuarioId, DateTime ahora, CancellationToken ct = default);

    /// <summary>
    /// Auditoria 17-dic-2026, hallazgo 4: suma un codigo malo del segundo paso del inicio de sesion
    /// a su PROPIO contador (mfa_fallos_seguidos), en UNA sentencia atomica, con las mismas reglas
    /// que <see cref="SumarIntentoFallidoAsync"/>: bloqueada no cuenta nada, y solo el fallo que
    /// llega a <paramref name="fallosParaBloquear"/> bloquea. Ese fallo deja bloqueada_hasta en
    /// <c>ahora + min(primerBloqueo · 2^mfa_bloqueos_seguidos, tope)</c>, el contador en cero y la
    /// escalada un nivel mas arriba. Devuelve el fin del bloqueo SOLO para el fallo que lo disparo
    /// (uno por bloqueo); nulo en los demas casos.
    /// </summary>
    Task<DateTime?> SumarFalloDelSegundoPasoAsync(
        Guid usuarioId, DateTime ahora, int fallosParaBloquear, TimeSpan primerBloqueo, TimeSpan tope,
        CancellationToken ct = default);

    // --- MFA (decision de Pablo, 22-nov-2026). Las tres son atomicas: gastan o no gastan. ---

    /// <summary>La cuenta cuyo desafio de segundo paso tiene ese hash, o nulo.</summary>
    Task<Usuario?> PorDesafioMfaAsync(string hashDesafio, CancellationToken ct = default);

    /// <summary>«No fui yo» (25-nov-2026): la cuenta cuyo enlace del correo de activacion tiene ese hash.</summary>
    Task<Usuario?> PorRevocacionMfaAsync(string hashRevocacion, CancellationToken ct = default);

    /// <summary>
    /// Anota <paramref name="paso"/> como el ultimo paso TOTP aceptado, SOLO si es posterior al
    /// anterior. Devuelve falso si ese codigo (o uno mas nuevo) ya se uso: asi un codigo
    /// interceptado no sirve una segunda vez, ni siquiera dentro de sus 30 segundos.
    /// </summary>
    Task<bool> GastarPasoTotpAsync(Guid usuarioId, long paso, CancellationToken ct = default);

    /// <summary>Quita ese codigo de respaldo de los que quedan. Falso si no estaba (o ya se uso).</summary>
    Task<bool> GastarCodigoRespaldoAsync(Guid usuarioId, string hashCodigo, CancellationToken ct = default);

    /// <summary>Borra el desafio si es ese y sigue vigente. Falso si ya se uso o vencio.</summary>
    Task<bool> GastarDesafioMfaAsync(Guid usuarioId, string hashDesafio, DateTime ahora, CancellationToken ct = default);
}
