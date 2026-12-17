using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>N3. Un cupo fundador y su plazo. <c>ReservadoHasta</c> nulo = confirmado.</summary>
public sealed record EstadoCupoFundador(short Numero, DateTime? ReservadoHasta)
{
    public bool Confirmado => ReservadoHasta is null;
    public bool ReservaVigente(DateTime ahora) => ReservadoHasta is { } h && h > ahora;
}
