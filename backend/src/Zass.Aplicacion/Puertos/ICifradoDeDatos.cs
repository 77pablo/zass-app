using Zass.Dominio.Agenda;
using Zass.Dominio.Catalogo;
using Zass.Dominio.Comun;
using Zass.Dominio.Credenciales;
using Zass.Dominio.Identidad;
using Zass.Dominio.Reputacion;
using Zass.Dominio.Suscripciones;
using Zass.Dominio.Tarjetas;

namespace Zass.Aplicacion.Puertos;

/// <summary>RN-S1-06. La direccion literal se guarda cifrada y no se indexa.</summary>
public interface ICifradoDeDatos
{
    byte[] Cifrar(string texto);
    string Descifrar(byte[] datos);

    /// <summary>
    /// Igual que <see cref="Cifrar(string)"/>, pero el dato queda ATADO a <paramref name="datosAsociados"/>
    /// (AAD de AES-GCM): no se cifran ni se guardan, pero hay que darlos iguales para descifrar. Sirve
    /// para que un dato cifrado de una fila no se pueda copiar a la fila de otra persona.
    /// </summary>
    byte[] Cifrar(string texto, ReadOnlySpan<byte> datosAsociados);

    /// <summary>Falla si <paramref name="datosAsociados"/> no son los mismos con que se cifró.</summary>
    string Descifrar(byte[] datos, ReadOnlySpan<byte> datosAsociados);
}
