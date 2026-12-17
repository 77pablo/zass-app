using Zass.Aplicacion.Catalogo;
using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Puertos;
using Zass.Aplicacion.Suscripciones;
using Zass.Dominio.Agenda;
using Zass.Dominio.Comun;
using Zass.Dominio.Reputacion;

namespace Zass.Aplicacion.Agenda;

public sealed partial class ServicioAgenda : IServicioAgenda
{
    // ------------------------------------------------------------- lo compartido

    /// <summary>
    /// 422 y no 403, igual que publicar el perfil (la otra mitad de RN-S1-02): la pantalla de
    /// agendar muestra el texto y CONSERVA la hora elegida, que es lo que conviene mientras la
    /// persona va a verificar su correo. Un 409 le soltaría la hora y recargaría el calendario.
    /// </summary>
    private const string MensajeSinVerificar =
        "Verifica tu correo para pedir una hora. Te enviamos el enlace al crear tu cuenta.";

    /// <summary>
    /// RN-S1-02: correo verificado y cuenta activa. Es la misma condición que
    /// <c>ServicioResenas.HabilitadoAsync</c>, sin el rol: agendar no exige ser buscador.
    /// </summary>
    private async Task<bool> PuedeAgendarAsync(Guid usuarioId, CancellationToken ct)
    {
        var usuario = await _identidad.ObtenerUsuarioAsync(usuarioId, ct);
        return usuario is { CorreoVerificado: true, Estado: EstadoCuenta.Activa };
    }

    /// <summary>
    /// CC-04: la clave existe, pero la usó otra persona (o es de otra cadena de
    /// reprogramaciones). Es un conflicto NEUTRO: no dice de quién es ni qué cita creó, y se
    /// responde antes de llegar al índice único, que lo convertiría en un 500. Para el
    /// cliente es lo mismo que «la hora ya no está»: recarga y genera una clave nueva.
    /// </summary>
    private static Resultado<CitaDto> ClaveAjena() => Resultado.Falla<CitaDto>(
        Fallas.Conflicto,
        "No pudimos procesar esta solicitud. Vuelve a cargar la página e inténtalo de nuevo.");

    private enum Papel { Ninguno, Buscador, Prestador }

    /// <summary>
    /// Qué es quien actúa respecto de esta cita. <c>Ninguno</c> también cuando la cita no
    /// existe: quien llama responde 404 en los dos casos, y así probar identificadores no
    /// dice de quién es una cita.
    /// </summary>
    private static Papel QuienEs(Cita? cita, AutorDeCambio autor)
    {
        if (cita is null) return Papel.Ninguno;
        if (autor.PerfilPrestadorId is { } perfil && cita.PerfilPrestadorId == perfil)
            return Papel.Prestador;
        return cita.BuscadorId == autor.UsuarioId ? Papel.Buscador : Papel.Ninguno;
    }

    /// <summary>Confirmar y rechazar son del prestador, y solo desde `solicitada`.</summary>
    private async Task<(Cita? Cita, Resultado<CitaDto>? Falla)> ParaResponderAsync(
        Guid citaId, AutorDeCambio autor, CancellationToken ct)
    {
        var cita = await _repo.CitaParaCambioAsync(citaId, ct);
        return QuienEs(cita, autor) is Papel.Prestador
            ? (cita, null)
            : (null, Resultado.Falla<CitaDto>(Fallas.NoEncontrado, "Esa cita no existe."));
    }

    /// <summary>
    /// El historial inmutable de TBL-19 y la versión optimista, en un solo sitio: cada
    /// transición deja su fila, y olvidarse de una dejaría un cambio de estado sin rastro.
    /// </summary>
    private async Task CerrarCambioAsync(
        Cita cita, EstadoCita anterior, TipoCambio tipo, AutorDeCambio autor,
        string? motivo, bool tardio, DateTime ahora, CancellationToken ct)
    {
        cita.Version++;
        _repo.AgregarCambio(new CambioCita
        {
            CitaId = cita.Id,
            Tipo = tipo,
            EstadoAnterior = anterior,
            EstadoNuevo = cita.Estado,
            RealizadoPor = autor.UsuarioId,
            Motivo = motivo,
            EsTardio = tardio,
            OcurridoEn = ahora,
        });

        // El motivo puede ser privado: al registro de auditoría va el QUÉ y no el por qué. Si
        // fue tardía sí va, porque es un hecho de la cita y no una explicación de nadie.
        _auditor.Registrar(Auditar.Entrada(
            $"cita_{tipo.ToString().ToLowerInvariant()}", "cita", cita.Id, ahora,
            actorId: autor.UsuarioId,
            contexto: new { estado = cita.Estado.ToString(), tardio }));

        await _trabajo.GuardarAsync(ct);
    }

    private static string? Limpiar(string? texto) =>
        string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
