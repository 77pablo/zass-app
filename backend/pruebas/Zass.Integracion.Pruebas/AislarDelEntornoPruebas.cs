using System.Reflection;
using System.Runtime.CompilerServices;

namespace Zass.Integracion.Pruebas;

/// <summary>
/// Issue #288. El CI no tiene variables Zass__* en la maquina, asi que el entorno hostil se fabrica
/// aqui, con nombres que ninguna configuracion lee (no se pisa a las pruebas que corren en paralelo).
/// </summary>
public class AislarDelEntornoPruebas
{
    private const string ConDosGuiones = "Zass__PruebaAislamiento__Marca";
    private const string EnMayusculas = "ZASS__PRUEBAAISLAMIENTO__MAYUSCULAS";
    private const string ConUnGuion = "ZASS_PRUEBA_AISLAMIENTO_UN_GUION";

    [Fact]
    public void Borra_del_proceso_las_Zass__y_deja_las_de_un_guion()
    {
        Environment.SetEnvironmentVariable(ConDosGuiones, "r2");
        Environment.SetEnvironmentVariable(EnMayusculas, "r2");
        Environment.SetEnvironmentVariable(ConUnGuion, "se queda");
        try
        {
            AislarDelEntorno.Aislar();

            Assert.Null(Environment.GetEnvironmentVariable(ConDosGuiones));
            // En Linux (el CI) los nombres distinguen mayusculas; la configuracion de .NET no.
            Assert.Null(Environment.GetEnvironmentVariable(EnMayusculas));
            // Como ZASS_CADENA_PRUEBAS: un solo guion, no es configuracion de la API.
            Assert.Equal("se queda", Environment.GetEnvironmentVariable(ConUnGuion));
        }
        finally
        {
            Environment.SetEnvironmentVariable(ConDosGuiones, null);
            Environment.SetEnvironmentVariable(EnMayusculas, null);
            Environment.SetEnvironmentVariable(ConUnGuion, null);
        }
    }

    [Fact]
    public void Corre_sola_al_cargar_el_ensamblado()
    {
        // Sin [ModuleInitializer] la limpieza existiria pero nadie la llamaria.
        var metodo = typeof(AislarDelEntorno).GetMethod(
            nameof(AislarDelEntorno.Aislar), BindingFlags.Static | BindingFlags.NonPublic);

        Assert.NotNull(metodo);
        Assert.True(metodo!.IsDefined(typeof(ModuleInitializerAttribute)));
    }
}
