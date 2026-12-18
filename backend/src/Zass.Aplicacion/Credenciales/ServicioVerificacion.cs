using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Identidad;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;

namespace Zass.Aplicacion.Credenciales;

/// <summary>CU-06. Ver <see cref="IServicioVerificacion"/>.</summary>
public sealed class ServicioVerificacion : IServicioVerificacion
{
    /// <summary>CC-03: cuánto dura la reserva de una credencial tomada.</summary>
    public static readonly TimeSpan DuracionDeLaReserva = TimeSpan.FromMinutes(30);

    public const int LargoMinimoDetalle = 10;
    public const int LargoMinimoDetalleSinDocumentos = 20;
    public const int LargoMaximoDetalle = 1000;

    /// <summary>Auditoría 17-dic-2026, hallazgo 3: verificar sin confirmar el RUT de la cuenta.</summary>
    public const string MensajeFaltaConfirmarRut = "Confirma que el documento corresponde al RUT de esta cuenta.";

    /// <summary>Auditoría 17-dic-2026, hallazgo 3: una cuenta sin RUT no tiene con qué cotejar el documento.</summary>
    public const string MensajeCuentaSinRut =
        "La cuenta no tiene RUT registrado: no se puede aprobar hasta que lo complete.";

    private readonly IRepositorioCredenciales _repo;
    private readonly IServicioIdentidad _identidad;
    private readonly IUnidadDeTrabajo _trabajo;
    private readonly IRelojSistema _reloj;
    private readonly IAuditor _auditor;
    private readonly OpcionesVerificacion _opciones;
    private readonly IAlmacenDeArchivos? _almacen;

    public ServicioVerificacion(
        IRepositorioCredenciales repo, IServicioIdentidad identidad, IUnidadDeTrabajo trabajo,
        IRelojSistema reloj, IAuditor auditor, OpcionesVerificacion opciones,
        IAlmacenDeArchivos? almacen = null)
    {
        _repo = repo;
        _identidad = identidad;
        _trabajo = trabajo;
        _reloj = reloj;
        _auditor = auditor;
        _opciones = opciones;
        _almacen = almacen;
    }

    // ------------------------------------------------------------- API-29

    public async Task<IReadOnlyList<CredencialEnColaDto>> ColaAsync(
        Guid verificadorId, CancellationToken ct = default)
    {
        var ahora = _reloj.Ahora;
        var cola = await _repo.ColaAsync(verificadorId, ahora, ct);

        // El repositorio ya filtró; esta guarda repite RN-S2-09 por si otro lo implementa distinto:
        // ver la propia cuenta en la cola es justo lo que la regla quiere evitar.
        // Auditoria 17-dic-2026, hallazgo 5: la cola filtra solo por el id exacto, a proposito. Preguntar
        // EsMismaPersonaAsync por cada prestador de la cola costaria consultas por fila y no se puede
        // expresar en el SQL del repositorio. Lo que importa es que la credencial de otra cuenta de la
        // misma persona no se pueda tomar, resolver ni abrir: eso lo cierra NoRevisableAsync y
        // AbrirDocumentoAsync. Si aparece en la cola, tomarla responde como inexistente y queda auditado.
        var visibles = cola
            .Where(c => c.PerfilPrestador is null || c.PerfilPrestador.UsuarioId != verificadorId)
            .ToList();

        // Auditoría 17-dic-2026, hallazgo 3: el RUT de la cuenta dueña va solo en las que tengo
        // tomadas, y se pide a MOD-01 en UNA consulta para todas (nada de una por fila).
        var duenos = visibles
            .Where(c => EsMia(c, verificadorId, ahora) && c.PerfilPrestador is not null)
            .Select(c => c.PerfilPrestador!.UsuarioId)
            .Distinct().ToList();
        var titulares = await _identidad.TitularesAsync(duenos, ct);

        return visibles
            .Select(c => ADto(c, verificadorId, ahora, TitularDe(c, titulares)))
            .ToList();
    }

    // ------------------------------------------------------------- API-30

    public async Task<Resultado<CredencialEnColaDto>> TomarAsync(
        Guid verificadorId, Guid credencialId, CancellationToken ct = default)
    {
        var ahora = _reloj.Ahora;
        var enRevision = await _repo.PorIdParaRevisionAsync(credencialId, ct);

        var noEsRevisable = await NoRevisableAsync<CredencialEnColaDto>(
            enRevision, verificadorId, credencialId, "tomar", ct);
        if (noEsRevisable is not null) return noEsRevisable;
        var credencial = enRevision!;

        if (credencial.EsperandoPrestador)
            return Resultado.Falla<CredencialEnColaDto>(Fallas.Conflicto,
                "Esta credencial está esperando respuesta del prestador.");

        // 4D: si otro la tiene vigente, lo mismo que si perdiera la carrera.
        if (!credencial.ReservaVencida(ahora) && credencial.ReservadaPor != verificadorId)
            return Resultado.Falla<CredencialEnColaDto>(Fallas.Conflicto, "Otro verificador ya la tomó.");

        var hasta = ahora + DuracionDeLaReserva;
        if (!await _repo.ReservarAsync(credencialId, verificadorId, ahora, hasta, ct))
            return Resultado.Falla<CredencialEnColaDto>(Fallas.Conflicto, "Otro verificador ya la tomó.");

        _auditor.Registrar(Auditar.Entrada(
            "tomar_credencial", "credencial", credencialId, ahora, actorId: verificadorId,
            contexto: new { hasta, sinDocumentos = !credencial.TieneRespaldo() }));
        await _trabajo.GuardarAsync(ct);

        // La entidad cargada es anterior a la reserva: se muestra la que se acaba de fijar. Al
        // tomarla se ve con qué cuenta tiene que calzar el documento (hallazgo 3).
        var titular = await TitularAsync(credencial, ct);
        return Resultado.Ok(ADto(credencial, verificadorId, ahora, titular) with
        {
            ReservadaPorMi = true,
            ReservadaHasta = hasta,
        });
    }

    // ------------------------------------------------------------- API-31

    public async Task<Resultado<ResolucionDto>> ResolverAsync(
        ResolverCredencialCmd cmd, CancellationToken ct = default)
    {
        // Lo que no depende de la base, primero: RN-S2-06, un rechazo exige motivo escrito.
        var detalle = string.IsNullOrWhiteSpace(cmd.Detalle) ? null : cmd.Detalle.Trim();
        if (!Enum.IsDefined(cmd.Resultado))
            return Resultado.Falla<ResolucionDto>(Fallas.Validacion, "Elige qué hacer con la credencial.");
        // Auditoría 17-dic-2026, hallazgo 3: el sello exige que el Verificador declare que el
        // documento corresponde al RUT de la cuenta. Rechazar o pedir antecedentes no lo exige.
        if (cmd.Resultado == ResultadoVerificacion.Verificada && !cmd.RutConfirmado)
            return Resultado.Falla<ResolucionDto>(Fallas.Validacion, MensajeFaltaConfirmarRut);
        if (detalle is { Length: > LargoMaximoDetalle })
            return Resultado.Falla<ResolucionDto>(Fallas.Validacion,
                $"El detalle no puede superar los {LargoMaximoDetalle} caracteres.");

        if (cmd.Resultado == ResultadoVerificacion.Rechazada)
        {
            if (cmd.Motivo is null || !Enum.IsDefined(cmd.Motivo.Value))
                return Resultado.Falla<ResolucionDto>(Fallas.Validacion, "Un rechazo necesita un motivo.");
            if (detalle is null || detalle.Length < LargoMinimoDetalle)
                return Resultado.Falla<ResolucionDto>(Fallas.Validacion,
                    $"Explica el rechazo con al menos {LargoMinimoDetalle} caracteres: el prestador lo va a leer.");
        }
        else if (cmd.Resultado == ResultadoVerificacion.AntecedentesSolicitados
                 && (detalle is null || detalle.Length < LargoMinimoDetalle))
            return Resultado.Falla<ResolucionDto>(Fallas.Validacion,
                $"Escribe qué falta, con al menos {LargoMinimoDetalle} caracteres.");

        var ahora = _reloj.Ahora;
        var enRevision = await _repo.PorIdParaRevisionAsync(cmd.CredencialId, ct);

        var noEsRevisable = await NoRevisableAsync<ResolucionDto>(
            enRevision, cmd.VerificadorId, cmd.CredencialId, "resolver", ct);
        if (noEsRevisable is not null) return noEsRevisable;
        var credencial = enRevision!;

        if (credencial.EsperandoPrestador)
            return Resultado.Falla<ResolucionDto>(Fallas.Conflicto,
                "Esta credencial está esperando respuesta del prestador.");

        // 4C.3: la reserva venció o la tomó otro.
        if (credencial.ReservadaPor != cmd.VerificadorId || credencial.ReservaVencida(ahora))
            return Resultado.Falla<ResolucionDto>(Fallas.Conflicto,
                "Ya no tienes reservada esta credencial. Tómala de nuevo para resolverla.");

        var sinDocumentos = !credencial.TieneRespaldo();
        if (cmd.Resultado == ResultadoVerificacion.Verificada && sinDocumentos)
        {
            // Con la bandera apagada una credencial sin respaldo no se verifica nunca (E-410).
            if (!_opciones.PermitirSinDocumentos)
                return Resultado.Falla<ResolucionDto>(Fallas.ReglaDeNegocio,
                    "Esta credencial no tiene documentos de respaldo disponibles: no se puede verificar.");

            // Sin documento, lo único que respalda el sello es lo que el Verificador escribe.
            if (detalle is null || detalle.Length < LargoMinimoDetalleSinDocumentos)
                return Resultado.Falla<ResolucionDto>(Fallas.Validacion,
                    $"Esta credencial no tiene documentos: explica cómo la comprobaste (al menos {LargoMinimoDetalleSinDocumentos} caracteres).");
        }

        // Hallazgo 3: sin RUT en la cuenta dueña (cuenta antigua, o ya no existe) no hay con qué
        // cotejar, y el sello no se da aunque el Verificador lo haya confirmado.
        if (cmd.Resultado == ResultadoVerificacion.Verificada
            && (await TitularAsync(credencial, ct))?.Rut is null)
            return Resultado.Falla<ResolucionDto>(Fallas.ReglaDeNegocio, MensajeCuentaSinRut);

        // CC-03 también aquí: solo una resolución concurrente consume la reserva.
        if (!await _repo.ConsumirReservaAsync(cmd.CredencialId, cmd.VerificadorId, ahora, ct))
            return Resultado.Falla<ResolucionDto>(Fallas.Conflicto,
                "Esta credencial ya fue resuelta o ya no la tienes reservada.");

        var verificacion = new Verificacion
        {
            CredencialId = credencial.Id,
            VerificadorId = cmd.VerificadorId,
            Resultado = cmd.Resultado,
            Detalle = detalle,
            ResueltaEn = ahora,
        };

        string accion;
        switch (cmd.Resultado)
        {
            case ResultadoVerificacion.Verificada:
                credencial.Verificar(cmd.VerificadorId, ahora);
                verificacion.VigenciaHasta = credencial.VenceEn;
                accion = sinDocumentos ? "verificar_sin_documentos" : "verificar_credencial";
                break;
            case ResultadoVerificacion.Rechazada:
                credencial.Rechazar();
                verificacion.Motivo = cmd.Motivo;
                accion = "rechazar_credencial";
                break;
            default:
                credencial.PedirAntecedentes();
                accion = "pedir_antecedentes";
                break;
        }
        _repo.AgregarVerificacion(verificacion);

        // RN-S2-08: quién, cuándo y por qué.
        _auditor.Registrar(Auditar.Entrada(
            accion, "credencial", credencial.Id, ahora, actorId: cmd.VerificadorId,
            contexto: new
            {
                verificacionId = verificacion.Id,
                resultado = cmd.Resultado.ToString(),
                motivo = cmd.Motivo?.ToString(),
                detalle,
                sinDocumentos,
                // Hallazgo 3: en una verificación siempre es true (sin eso no se llega aquí).
                rutConfirmado = cmd.RutConfirmado,
            }));

        await _trabajo.GuardarAsync(ct);
        return Resultado.Ok(new ResolucionDto(credencial.Id, credencial.Estado, credencial.EsperandoPrestador));
    }

    // ------------------------------------------------------------- comunes

    /// <summary>
    /// Lo que impide revisar sin importar de qué lado venga: inexistente, cuenta propia (RN-S2-09,
    /// 4E.3: error genérico y queda registrado el intento) o ya resuelta (E-409). Nulo si sigue.
    /// </summary>
    private async Task<Resultado<T>?> NoRevisableAsync<T>(
        Credencial? credencial, Guid verificadorId, Guid credencialId, string intento, CancellationToken ct)
    {
        if (credencial is null)
            return Resultado.Falla<T>(Fallas.NoEncontrado, "No encontramos esa credencial.");

        if (await EsPropiaAsync(credencial, verificadorId, ct))
        {
            _auditor.Registrar(Auditar.Entrada(
                "intento_revisar_propia", "credencial", credencialId, _reloj.Ahora,
                actorId: verificadorId, contexto: new { intento }));
            await _trabajo.GuardarAsync(ct);
            return Resultado.Falla<T>(Fallas.NoEncontrado, "No encontramos esa credencial.");
        }

        if (credencial.Estado != EstadoCredencial.EnRevision)
        {
            var cuando = credencial.SelloEn is { } sello ? $" el {sello:dd-MM-yyyy}" : "";
            return Resultado.Falla<T>(Fallas.Conflicto, $"Esta credencial ya fue resuelta{cuando}.");
        }
        return null;
    }

    /// <summary>
    /// RN-S2-09: la credencial es del verificador si su perfil es de su cuenta o de otra cuenta de la
    /// misma persona. Auditoria 17-dic-2026, hallazgo 5: comparar solo el id dejaba pasar una segunda
    /// cuenta de prestador; quien decide si dos cuentas son la misma persona es MOD-01.
    /// </summary>
    private async Task<bool> EsPropiaAsync(Credencial credencial, Guid verificadorId, CancellationToken ct)
    {
        if (credencial.PerfilPrestador is not { } perfil) return false;
        if (perfil.UsuarioId == verificadorId) return true;
        return await _identidad.EsMismaPersonaAsync(perfil.UsuarioId, verificadorId, ct);
    }

    private static bool EsMia(Credencial c, Guid verificadorId, DateTime ahora) =>
        c.ReservadaPor == verificadorId && !c.ReservaVencida(ahora);

    /// <summary>El titular de la cuenta dueña de la credencial, o nulo si no tiene perfil o la cuenta no existe.</summary>
    private async Task<TitularDeCuenta?> TitularAsync(Credencial credencial, CancellationToken ct)
    {
        if (credencial.PerfilPrestador is not { } perfil) return null;
        var titulares = await _identidad.TitularesAsync(new[] { perfil.UsuarioId }, ct);
        return titulares.GetValueOrDefault(perfil.UsuarioId);
    }

    private static TitularDeCuenta? TitularDe(Credencial c, IReadOnlyDictionary<Guid, TitularDeCuenta> titulares) =>
        c.PerfilPrestador is { } perfil ? titulares.GetValueOrDefault(perfil.UsuarioId) : null;

    private static CredencialEnColaDto ADto(
        Credencial c, Guid verificadorId, DateTime ahora, TitularDeCuenta? titular)
    {
        var hoy = DateOnly.FromDateTime(ahora);
        var mia = EsMia(c, verificadorId, ahora);
        return new CredencialEnColaDto(
            c.Id,
            c.PerfilPrestador?.NombrePublico ?? "",
            c.PerfilPrestador?.Slug ?? "",
            c.Tipo, c.Nombre,
            c.EntidadCertificadora?.Nombre,
            c.EntidadCertificadora?.Catalogada,
            c.ObtenidaEn, c.VenceEn,
            c.VenceEn is { } vence && vence < hoy,
            c.Documentos.Count,
            !c.TieneRespaldo(),
            c.CreadaEn,
            mia,
            mia ? c.ReservadaHasta : null)
        {
            Respaldo = mia
                ? c.Documentos.OrderBy(d => d.SubidoEn).Select(ServicioCredenciales.ADto).ToList()
                : Array.Empty<MiDocumentoDto>(),
            // Hallazgo 3: el titular, solo en la que tengo tomada (es un dato personal).
            CuentaRut = mia ? titular?.Rut : null,
            CuentaTipo = mia ? titular?.Tipo : null,
            CuentaRazonSocial = mia && titular?.Tipo == TipoCuenta.Empresa ? titular.RazonSocial : null,
        };
    }

    // ------------------------------------------------------------- JQ-9

    public async Task<Resultado<DocumentoParaVer>> AbrirDocumentoAsync(
        Guid verificadorId, Guid credencialId, Guid documentoId, CancellationToken ct = default)
    {
        var ahora = _reloj.Ahora;
        var credencial = await _repo.PorIdParaRevisionAsync(credencialId, ct);

        // Todo lo que no sea "la tengo tomada yo, ahora" responde igual que un documento que no
        // existe: no se le confirma a nadie que ese título está ahí.
        var documento = credencial is not null
                        && credencial.Estado == EstadoCredencial.EnRevision
                        && credencial.ReservadaPor == verificadorId
                        && !credencial.ReservaVencida(ahora)
                        && !await EsPropiaAsync(credencial, verificadorId, ct)
            ? credencial.Documentos.FirstOrDefault(d => d.Id == documentoId)
            : null;

        if (documento is null)
            return Resultado.Falla<DocumentoParaVer>(Fallas.NoEncontrado, "No encontramos ese documento.");

        _auditor.Registrar(Auditar.Entrada(
            "ver_documento", "credencial", credencialId, ahora,
            actorId: verificadorId, contexto: new { documento = documentoId }));
        await _trabajo.GuardarAsync(ct);

        return await ServicioCredenciales.AbrirAsync(_almacen, documento, ct);
    }
}
