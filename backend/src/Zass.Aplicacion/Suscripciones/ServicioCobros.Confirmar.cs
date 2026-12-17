using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Suscripciones;

public sealed partial class ServicioCobros : IServicioCobros
{
    // ------------------------------------------------------------- Confirmar

    public async Task<Resultado<ConfirmacionDto>> ConfirmarAsync(
        AvisoDePasarela aviso, CancellationToken ct = default)
    {
        // Traducir y verificar el aviso es trabajo del adaptador: es el unico que sabe
        // como firma su pasarela. Si no lo puede leer, no se toca nada.
        var leido = await _pasarela.LeerConfirmacionAsync(aviso, ct);
        if (!leido.Exito || leido.Valor is null)
            return Resultado.Falla<ConfirmacionDto>(
                leido.Codigo ?? Fallas.Validacion,
                leido.Mensaje ?? "No se pudo leer la confirmación de la pasarela.");

        return await ResolverAsync(leido.Valor, ct);
    }

    /// <summary>
    /// Lo que se hace con un veredicto, venga del aviso de la pasarela (
    /// <see cref="ConfirmarAsync"/>) o del cobro automatico (
    /// <see cref="CobrarVencimientosAsync"/>).
    ///
    /// <para>
    /// Esta extraido para que esos dos caminos no se bifurquen: la idempotencia del
    /// intento, la comparacion del monto, el canje del cupon y la UNICA llamada a
    /// <see cref="IServicioSuscripciones.RegistrarPeriodoPagadoAsync"/> viven aqui y en
    /// ningun otro sitio. Dos copias de esta logica serian dos reglas de vigencia, y la
    /// segunda se enteraria tarde de cada arreglo de la primera.
    /// </para>
    /// </summary>
    private Task<Resultado<ConfirmacionDto>> ResolverAsync(
        CobroResuelto r, CancellationToken ct)
    {
        return _trabajo.EnTransaccionAsync(async t =>
        {
            // El bloqueo de fila. La segunda confirmacion del mismo cobro ESPERA aqui y,
            // cuando entra, lee el estado ya cambiado. Es lo mismo que hace CC-01 con el
            // bloque horario, y por la misma razon: comprobar y escribir sin bloqueo deja
            // una ventana en la que los dos creen ser el primero.
            var intento = await _repo.TomarIntentoAsync(r.IntentoDePagoId, t);
            if (intento is null)
                return Resultado.Falla<ConfirmacionDto>(
                    Fallas.NoEncontrado, "Ese cobro no existe.");

            // Aqui esta la idempotencia que importa: ya pagado, se devuelve lo mismo que
            // la primera vez y NO se vuelve a extender. La garantia ultima no es este
            // «if», es el indice unico ux_pago_intento: un intento, un pago como maximo.
            if (intento.Estado == EstadoIntentoPago.Pagado)
            {
                var s = await _repo.PorIdAsync(intento.SuscripcionId, t);
                return Resultado.Ok(new ConfirmacionDto(
                    intento.Id, Aprobado: true, intento.Estado.ToString(),
                    s?.VigenteHasta, "Este pago ya estaba registrado.", Nueva: false));
            }

            if (intento.Estado != EstadoIntentoPago.Pendiente)
            {
                // Un «pagado» sobre un intento ya cerrado como fallido no deberia pasar desde que
                // el pendiente no cierra, pero si pasa es plata cobrada sin mes: que quede a la
                // vista para revisarla a mano, no solo en el registro de la pasarela.
                if (r.Aprobado)
                {
                    _auditor.Registrar(Auditar.Entrada(
                        "cobro_pagado_sobre_intento_cerrado", "intentos_de_pago", intento.Id,
                        _reloj.Ahora, contexto: new { estado = intento.Estado.ToString(), monto = r.MontoConfirmado }));
                    await _trabajo.GuardarAsync(t);
                }
                return Resultado.Falla<ConfirmacionDto>(
                    Fallas.Conflicto,
                    $"Ese cobro ya se cerró como {intento.Estado.ToString().ToLowerInvariant()}. "
                    + "Empieza un pago nuevo.");
            }

            // La pasarela todavia no sabe (22-nov-2026): el intento NO se cierra. Antes esto caia
            // en el rechazo de abajo, el intento quedaba Fallido y el aviso de «pagada» que
            // llegaba despues encontraba «ya se cerró como fallido»: la persona pagaba y no
            // recibia su mes.
            if (r.Pendiente)
            {
                _auditor.Registrar(Auditar.Entrada(
                    "cobro_pendiente", "intentos_de_pago", intento.Id, _reloj.Ahora,
                    contexto: new { referencia = r.ReferenciaPasarela }));
                await _trabajo.GuardarAsync(t);
                return Resultado.Ok(new ConfirmacionDto(
                    intento.Id, Aprobado: false, intento.Estado.ToString(), null,
                    "Tu pago se está procesando. Cuando la pasarela lo confirme, tu suscripción se actualiza sola.",
                    Nueva: false, Pendiente: true));
            }

            if (!r.Aprobado)
            {
                intento.MarcarFallido(_reloj.Ahora, r.MotivoFallo);

                // Una inscripcion rechazada NO suelta el cupo (20-nov-2026): el cupo se tomo sin
                // tarjeta y es de la persona hasta que termine su mes gratis. Puede probar con
                // otra tarjeta; si el mes termina sin ninguna, lo libera el trabajo diario.

                _auditor.Registrar(Auditar.Entrada(
                    "cobro_rechazado", "intentos_de_pago", intento.Id, _reloj.Ahora,
                    contexto: new { motivo = r.MotivoFallo }));
                await _trabajo.GuardarAsync(t);

                // Exito del caso de uso, no del cobro: una tarjeta rechazada es un
                // desenlace normal y la pantalla tiene que poder contarlo con calma.
                return Resultado.Ok(new ConfirmacionDto(
                    intento.Id, Aprobado: false, intento.Estado.ToString(), null,
                    r.MotivoFallo ?? "El pago no se completó. Puedes intentarlo otra vez.",
                    Nueva: true));
            }

            // Lo que la pasarela dice que cobro, contra lo que guardamos antes de salir a
            // internet. No se extiende nada si no coinciden: un mes a mitad de precio por
            // un aviso manipulado es peor que un cobro que hay que revisar a mano.
            if (r.MontoConfirmado is { } confirmado && confirmado != intento.Monto)
            {
                _auditor.Registrar(Auditar.Entrada(
                    "cobro_monto_no_coincide", "intentos_de_pago", intento.Id, _reloj.Ahora,
                    contexto: new { esperado = intento.Monto, confirmado }));
                await _trabajo.GuardarAsync(t);
                return Resultado.Falla<ConfirmacionDto>(
                    Fallas.Conflicto,
                    "El monto confirmado no coincide con el del cobro. No se registró nada.");
            }

            // RN-S7-01 y «al cupo 50 se cierra» (decisión de Pablo, 12-nov): una inscripcion solo
            // hace fundador a quien tiene un cupo. Si la reserva vencio y el cupo lo tomo otra
            // persona, el aviso puede llegar igual (la persona inscribio la tarjeta tarde):
            // antes se ignoraba el resultado de confirmar y quedaba un fundador SIN cupo, y se
            // podian pasar de 50 (defecto 1 del informe JQ-7). Se mira ANTES de marcar pagado.
            //
            // Si todavia queda un cupo libre, se le da ese (decisión de Pablo, 20-nov): rechazar
            // a alguien que ya inscribio su tarjeta mientras sobran cupos no protege nada. Solo
            // con los 50 tomados se le dice que no alcanzo.
            if (intento.Tipo == TipoDeIntento.Inscripcion)
            {
                var cupo = await _suscripciones.ConfirmarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                if (!cupo.Exito)
                {
                    var otro = await _suscripciones.ReservarCupoFundadorAsync(intento.PerfilPrestadorId, ct: t);
                    if (otro.Exito)
                        cupo = await _suscripciones.ConfirmarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                }
                if (!cupo.Exito)
                {
                    const string sinCupo =
                        "El cupo que habías reservado venció y mientras tanto se tomaron todos los del plan fundador.";
                    intento.MarcarFallido(_reloj.Ahora, sinCupo);
                    _auditor.Registrar(Auditar.Entrada(
                        "inscripcion_sin_cupo", "intentos_de_pago", intento.Id, _reloj.Ahora,
                        contexto: new { perfil = intento.PerfilPrestadorId }));
                    await _trabajo.GuardarAsync(t);

                    // Exito del caso de uso y no del cupo, igual que un rechazo de la tarjeta:
                    // la pasarela no tiene que reintentar, y la pantalla lo cuenta con calma.
                    return Resultado.Ok(new ConfirmacionDto(
                        intento.Id, Aprobado: false, intento.Estado.ToString(), null,
                        sinCupo + " No se cobró nada.", Nueva: true));
                }
            }

            if (r.ReferenciaPasarela is not null) intento.ReferenciaPasarela = r.ReferenciaPasarela;

            // RN-S7-01: una INSCRIPCION no extiende un mes pagado ni crea fila de pago,
            // porque no se cobro nada. Lo que hace es dejar el cupo definitivo (ya hecho
            // arriba) y arrancar el mes gratis.
            if (intento.Tipo == TipoDeIntento.Inscripcion)
            {
                // Antes de marcar el intento como pagado: si la regla del mes gratis lo rechaza
                // (quien ya pago otro plan), el intento tiene que poder quedar fallido.
                var cambio = await _suscripciones.PasarAFundadorConMesGratisAsync(
                    intento.SuscripcionId, intento.ReferenciaPasarela, t);
                if (!cambio.Exito)
                {
                    // Igual que «inscripcion_sin_cupo»: el cupo (que se confirmo unas lineas
                    // antes) se suelta, el intento queda fallido con su motivo y la pantalla lo
                    // cuenta con calma. Exito del caso de uso, para que la pasarela no reintente.
                    await _suscripciones.LiberarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                    var motivo = cambio.Mensaje ?? "No se pudo confirmar la inscripción.";
                    intento.MarcarFallido(_reloj.Ahora, motivo);
                    _auditor.Registrar(Auditar.Entrada(
                        "inscripcion_rechazada_mes_gratis", "intentos_de_pago", intento.Id,
                        _reloj.Ahora, contexto: new { perfil = intento.PerfilPrestadorId }));
                    await _trabajo.GuardarAsync(t);

                    return Resultado.Ok(new ConfirmacionDto(
                        intento.Id, Aprobado: false, intento.Estado.ToString(), null,
                        motivo + " No se cobró nada.", Nueva: true));
                }

                intento.MarcarPagado(_reloj.Ahora);

                _auditor.Registrar(Auditar.Entrada(
                    "inscripcion_fundador_confirmada", "intentos_de_pago", intento.Id,
                    _reloj.Ahora, contexto: new { vigenteHasta = cambio.Valor }));

                await _trabajo.GuardarAsync(t);

                return Resultado.Ok(new ConfirmacionDto(
                    intento.Id, Aprobado: true, intento.Estado.ToString(), cambio.Valor,
                    "Tu cupo de fundador quedó confirmado y tus 3 meses gratis empezaron a correr.",
                    Nueva: true));
            }

            intento.MarcarPagado(_reloj.Ahora);

            // El llamador que faltaba. Toda la regla de vigencia sigue viviendo alli y no
            // aqui: quien paga el dia 25 de un mes de 30 no pierde los 5 que le quedaban.
            //
            // La decision de si extender desde el vencimiento original sale del INTENTO:
            // si es un cobro automatico (ClaveIdempotencia empieza con el prefijo),
            // se extiende desde el VigenteHasta de la suscripcion TAL COMO ESTA.
            // VencerExpiradasAsync solo cambia Estado, no VigenteHasta.
            // Si no es cobro automatico (pago manual), se queda la logica de siempre
            // (desde hoy si ya vencio).
            var esCobroAutomatico = intento.ClaveIdempotencia?.StartsWith(PrefijoCobroAutomatico) == true;

            // El plan que se PAGO es el que queda (22-nov-2026). Antes la suscripcion se quedaba
            // con el plan que tenia: quien pagaba Profesional seguia en «prueba» y no recibia lo
            // que pago, y el cobro automatico (que lee el plan de la suscripcion) no le cobraba.
            //
            // El plan fundador solo con cupo: el cupo se reservo al empezar a pagar, y aqui se
            // deja definitivo. Si la reserva vencio y se la llevo otro, se prueba con un cupo
            // libre (igual que la inscripcion); sin ninguno, la persona YA pago y el mes se
            // acredita igual, pero en el plan mensual (Esencial): nunca un pago sin acreditar, y
            // nunca un fundador numero 51. Queda auditado para revisarlo a mano.
            var plan = await _repo.PlanPorIdAsync(intento.PlanId, t);
            var planQueQueda = plan?.Id;
            if (plan?.Codigo == ServicioSuscripciones.PlanFundador)
            {
                var cupo = await _suscripciones.ConfirmarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                if (!cupo.Exito
                    && (await _suscripciones.ReservarCupoFundadorAsync(intento.PerfilPrestadorId, ct: t)).Exito)
                    cupo = await _suscripciones.ConfirmarCupoFundadorAsync(intento.PerfilPrestadorId, t);
                if (!cupo.Exito)
                {
                    planQueQueda = (await _repo.PlanPorCodigoAsync(ServicioSuscripciones.PlanMensual, t))?.Id;
                    _auditor.Registrar(Auditar.Entrada(
                        "cobro_fundador_sin_cupo", "intentos_de_pago", intento.Id, _reloj.Ahora,
                        contexto: new { monto = intento.Monto, planQueQueda }));
                }
            }

            var pagado = await _suscripciones.RegistrarPeriodoPagadoAsync(
                intento.SuscripcionId, intento.Meses, intento.Monto,
                intento.ReferenciaPasarela, intento.Id, esCobroAutomatico, planQueQueda, t);
            if (!pagado.Exito)
                return Resultado.Falla<ConfirmacionDto>(pagado.Codigo!, pagado.Mensaje!);

            // El canje nace con el pago y no antes: si naciera al crear el intento, una
            // tarjeta rechazada le quemaria el cupon a quien no llego a pagar nada.
            //
            // Y si YA hay canje (dos intentos con el mismo cupon, pagados los dos), el mes se
            // acredita igual —la persona pago ese monto— y no se crea un segundo canje: hasta el
            // 22-nov-2026 el INSERT chocaba con ux_canje_cupon_perfil, la transaccion entera se
            // deshacia con un 500 y el pago quedaba sin acreditar.
            var yaCanjeado = intento.CodigoCupon is not null
                             && await _repo.YaCanjeoCuponAsync(intento.PerfilPrestadorId, t);
            if (yaCanjeado)
                _auditor.Registrar(Auditar.Entrada(
                    "cupon_ya_canjeado_pago_acreditado", "intentos_de_pago", intento.Id, _reloj.Ahora,
                    contexto: new { cupon = intento.CodigoCupon, descuento = intento.MontoDescuento }));
            else if (intento.CodigoCupon is { } codigoCupon)
                _repo.AgregarCanje(new CanjeDeCupon
                {
                    CodigoCupon = codigoCupon,
                    PerfilPrestadorId = intento.PerfilPrestadorId,
                    PagoId = pagado.Valor,
                    MontoDescontado = intento.MontoDescuento,
                    CanjeadoEn = _reloj.Ahora,
                });

            _auditor.Registrar(Auditar.Entrada(
                "cobro_confirmado", "intentos_de_pago", intento.Id, _reloj.Ahora,
                contexto: new { monto = intento.Monto, cupon = intento.CodigoCupon }));

            await _trabajo.GuardarAsync(t);

            var suscripcion = await _repo.PorIdAsync(intento.SuscripcionId, t);
            return Resultado.Ok(new ConfirmacionDto(
                intento.Id, Aprobado: true, intento.Estado.ToString(),
                suscripcion?.VigenteHasta,
                "Pago registrado. Tu suscripción quedó vigente un mes más.", Nueva: true));
        }, ct);
    }
}
