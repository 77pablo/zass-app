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
/// Comprueba si una contrasena aparece en filtraciones de datos conocidas (Have I Been Pwned,
/// rango k-anonimo). Se usa ANTES de hashear para rechazar contrasenas comprometidas.
/// </summary>
public interface IContrasenasFiltradas
{
    Task<bool> EstaFiltradaAsync(string contrasena, CancellationToken ct = default);
}
