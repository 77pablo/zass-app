using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>Una credencial que CS-06 tiene que vencer, y a quién avisar.</summary>
public sealed record CredencialPorVencer(Guid CredencialId, Guid UsuarioId, string Nombre, DateOnly VenceEn);
