using Zass.Aplicacion.Comun;
using Zass.Aplicacion.Puertos;
using Zass.Dominio.Comun;
using Zass.Dominio.Suscripciones;

namespace Zass.Aplicacion.Suscripciones;

public sealed partial class ServicioCobros : IServicioCobros
{
    // ------------------------------------------------------------- Cotizar

    public async Task<Resultado<CotizacionDto>> CotizarAsync(
        Guid perfilPrestadorId, string codigoPlan, string? codigoCupon,
        CancellationToken ct = default)
    {
        var calculo = await CalcularAsync(perfilPrestadorId, codigoPlan, codigoCupon, ct);
        if (!calculo.Exito || calculo.Valor is null)
            return Resultado.Falla<CotizacionDto>(calculo.Codigo!, calculo.Mensaje!);

        var c = calculo.Valor;
        return Resultado.Ok(new CotizacionDto(
            CodigoPlan: c.Plan.Codigo,
            NombrePlan: c.Plan.Nombre,
            PrecioMensual: c.Plan.PrecioMensual,
            Descuento: c.Descuento,
            Total: c.Total,
            Cupon: c.Cupon?.Codigo,
            PorcentajeDescuento: c.Cupon?.PorcentajeDescuento,
            EsElPrimerMesQueSePaga: c.EsElPrimerMesQueSePaga,
            Detalle: c.Detalle()));
    }

    /// <summary>
    /// El calculo del precio, en UN sitio. Lo usan la cotizacion y el inicio del cobro: si
    /// cada uno lo hiciera por su cuenta, la pantalla podria mostrar un precio y el cobro
    /// salir con otro, y nadie se enteraria hasta que alguien reclamara.
    /// </summary>
    private async Task<Resultado<Calculo>> CalcularAsync(
        Guid perfilPrestadorId, string codigoPlan, string? codigoCupon, CancellationToken ct)
    {
        var ahora = _reloj.Ahora;

        if (!await _repo.ExistePerfilPrestadorAsync(perfilPrestadorId, ct))
            return Resultado.Falla<Calculo>(
                Fallas.NoEncontrado, "Ese perfil de prestador no existe.");

        var plan = await _repo.PlanPorCodigoAsync((codigoPlan ?? "").Trim().ToLowerInvariant(), ct);
        if (plan is null)
            return Resultado.Falla<Calculo>(Fallas.NoEncontrado, "Ese plan no existe.");

        // El plan de prueba no se cobra: es el mes gratis con el que empieza la cuenta.
        // Dejar pasar un cobro de cero crearia un intento que ninguna pasarela aceptaria.
        if (plan.PrecioMensual <= 0)
            return Resultado.Falla<Calculo>(
                Fallas.Validacion,
                $"El plan «{plan.Nombre}» no se paga: es el periodo de prueba.");

        // El cierre al cupo 50, dicho antes de cobrar nada. Quien YA tiene su cupo pasa
        // igual: el precio de lanzamiento es suyo mientras mantenga la suscripcion, y eso
        // vale tambien cuando ya no quedan cupos para nadie mas.
        if (plan.Codigo == ServicioSuscripciones.PlanFundador
            && await _repo.CupoFundadorDeAsync(perfilPrestadorId, ct) is null)
        {
            var estado = await _suscripciones.EstadoDelPlanFundadorAsync(ct);
            if (!estado.Exito) return Resultado.Falla<Calculo>(estado.Codigo!, estado.Mensaje!);
            if (!estado.Valor!.Abierto)
                return Resultado.Falla<Calculo>(
                    Fallas.Conflicto,
                    estado.Valor.Mensaje + " Puedes suscribirte al plan mensual.");
        }

        var yaPago = await _repo.TuvoMesPagadoAsync(perfilPrestadorId, ct);

        Cupon? cupon = null;
        var descuento = 0;
        if (!string.IsNullOrWhiteSpace(codigoCupon))
        {
            var codigo = NormalizarCupon(codigoCupon);
            cupon = await _repo.CuponPorCodigoAsync(codigo, ct);

            if (cupon is null)
                return Resultado.Falla<Calculo>(
                    Fallas.NoEncontrado, "Ese código de descuento no existe.");

            if (!cupon.Sirve(ahora))
                return Resultado.Falla<Calculo>(
                    Fallas.Validacion, "Ese código de descuento ya no está vigente.");

            // Una sola vez por cuenta (decision de Pablo, 12-nov-2026).
            if (await _repo.YaCanjeoCuponAsync(perfilPrestadorId, ct))
                return Resultado.Falla<Calculo>(
                    Fallas.Conflicto, "Esta cuenta ya usó un código de descuento.");

            // El descuento es del primer mes PAGADO, que no es el primer mes de la cuenta:
            // el primero es la prueba gratuita de 30 dias. Quien ya pago uno, ya lo gasto.
            if (yaPago)
                return Resultado.Falla<Calculo>(
                    Fallas.Conflicto,
                    "El descuento es para el primer mes que se paga, y esta cuenta ya pagó uno.");

            descuento = cupon.DescuentoSobre(plan.PrecioMensual);
        }

        return Resultado.Ok(new Calculo(plan, cupon, descuento, !yaPago));
    }

    private sealed record Calculo(
        Plan Plan, Cupon? Cupon, int Descuento, bool EsElPrimerMesQueSePaga)
    {
        public int Total => Plan.PrecioMensual - Descuento;

        public string Detalle() => Cupon is null
            ? $"{Plan.Nombre}: ${Plan.PrecioMensual} al mes."
            : $"{Plan.Nombre}: ${Plan.PrecioMensual} al mes, menos {Cupon.PorcentajeDescuento} % "
              + $"del primer mes con el código {Cupon.Codigo}. Pagas ${Total}.";
    }
}
