using System.Collections;
using System.Runtime.CompilerServices;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// Issue #288. Las pruebas de integracion levantan la API con WebApplicationFactory, y la API lee
/// las variables de entorno de la maquina (<c>Zass__Seccion__Clave</c> es <c>Zass:Seccion:Clave</c>).
/// En un PC con, por ejemplo, <c>Zass__Archivos__Proveedor=r2</c> a medio configurar, la API se caia
/// al arrancar y 75 pruebas daban 500 en local mientras el CI seguia en verde. Solo una de las nueve
/// fabricas fijaba el almacen a mano; las demas heredaban lo que tuviera la maquina.
///
/// <para>
/// Aqui se borran del PROCESO de pruebas (no de la maquina) todas las <c>Zass__*</c> antes de que
/// corra la primera prueba. Cada prueba recibe solo la configuracion que ella misma declara.
/// No toca <c>ZASS_CADENA_PRUEBAS</c> (un guion bajo): esa es la de las pruebas, y el CI la usa.
/// </para>
/// </summary>
internal static class AislarDelEntorno
{
    internal const string Prefijo = "Zass__";

    [ModuleInitializer]
    internal static void Aislar()
    {
        foreach (DictionaryEntry variable in Environment.GetEnvironmentVariables())
        {
            var nombre = (string)variable.Key;
            if (nombre.StartsWith(Prefijo, StringComparison.OrdinalIgnoreCase))
                Environment.SetEnvironmentVariable(nombre, null);
        }
    }
}
