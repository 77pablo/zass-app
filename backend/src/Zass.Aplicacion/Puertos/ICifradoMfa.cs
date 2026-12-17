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
/// El cifrado del secreto de la verificación en dos pasos. Es una interfaz propia para poder darle
/// una clave distinta de la de direcciones sin tocar cómo se cifran las direcciones.
/// </summary>
public interface ICifradoMfa : ICifradoDeDatos
{
}
