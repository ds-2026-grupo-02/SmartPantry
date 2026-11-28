using System.Linq;
using Shouldly;
using Xunit;

namespace SmartPantry.Advertencias;

public class EquivalenciasAlergenos_Tests
{
    [Theory]
    [InlineData("milk", "leche")]
    [InlineData("Leche", "leche")]
    [InlineData("lactosa", "leche")]
    [InlineData("soybeans", "soja")]
    [InlineData("Maní", "mani")]
    [InlineData("MANÍ", "mani")]
    [InlineData("peanuts", "mani")]
    [InlineData("  TRIGO ", "gluten")]
    [InlineData("nuts", "frutos_secos")]
    [InlineData("Frutos  Secos", "frutos_secos")]
    [InlineData("sesame-seeds", "sesamo")]
    [InlineData("sulphur-dioxide-and-sulphites", "sulfitos")]
    [InlineData("eggs", "huevo")]
    [InlineData("crustaceans", "crustaceos")]
    public void ClaveCanonica_Deberia_Resolver_Sinonimos_En_Espanol_E_Ingles(string termino, string claveEsperada)
    {
        EquivalenciasAlergenos.ClaveCanonica(termino).ShouldBe(claveEsperada);
    }

    [Theory]
    [InlineData("salsa")]
    [InlineData("harina de trigo")]
    [InlineData("")]
    [InlineData(null)]
    public void ClaveCanonica_Deberia_Devolver_Null_Si_El_Termino_Completo_No_Es_Un_Sinonimo(string? termino)
    {
        EquivalenciasAlergenos.ClaveCanonica(termino).ShouldBeNull();
    }

    [Fact]
    public void ClavesContenidas_Deberia_Encontrar_El_Alergeno_Dentro_De_Una_Frase()
    {
        EquivalenciasAlergenos.ClavesContenidas("LECHE DESCREMADA EN POLVO").ToArray()
            .ShouldBe(new[] { "leche" });

        EquivalenciasAlergenos.ClavesContenidas("lecitina de soja").ToArray()
            .ShouldBe(new[] { "soja" });

        EquivalenciasAlergenos.ClavesContenidas("harina de trigo (gluten) 20%").ToArray()
            .ShouldBe(new[] { "gluten" });
    }

    [Fact]
    public void ClavesContenidas_Deberia_Devolver_Varias_Claves_Si_El_Termino_Menciona_Varios_Alergenos()
    {
        EquivalenciasAlergenos.ClavesContenidas("leche y huevo").OrderBy(c => c).ToArray()
            .ShouldBe(new[] { "huevo", "leche" });
    }

    [Theory]
    [InlineData("salsa")]
    [InlineData("agua")]
    [InlineData("")]
    [InlineData(null)]
    public void ClavesContenidas_Deberia_Devolver_Vacio_Si_No_Hay_Alergenos_Conocidos(string? termino)
    {
        EquivalenciasAlergenos.ClavesContenidas(termino).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("milk", "LECHE DESCREMADA EN POLVO", true)]
    [InlineData("leche de vaca", "milk", true)]
    [InlineData("soja", "soybeans", true)]
    [InlineData("frutos secos", "nuts", true)]
    [InlineData("avellanas", "nuts", true)]
    [InlineData("Maní", "peanuts", true)]
    [InlineData("mani", "nuts", false)]
    [InlineData("gluten", "soybeans", false)]
    [InlineData("sal", "salsa", false)]
    [InlineData(null, "milk", false)]
    [InlineData("milk", null, false)]
    public void Equivalentes_Deberia_Comparar_Por_Grupo(string? vigilado, string? producto, bool esperado)
    {
        EquivalenciasAlergenos.Equivalentes(vigilado, producto).ShouldBe(esperado);
    }
}
