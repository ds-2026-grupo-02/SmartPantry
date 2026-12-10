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
    [InlineData("almendras", "frutos_secos")]
    [InlineData("sesame-seeds", "sesamo")]
    [InlineData("sulphur-dioxide-and-sulphites", "sulfitos")]
    [InlineData("eggs", "huevo")]
    [InlineData("crustaceans", "crustaceos")]
    [InlineData("camarón", "crustaceos")]
    public void ClaveCanonica_Deberia_Resolver_Sinonimos_En_Espanol_E_Ingles(string termino, string claveEsperada)
    {
        EquivalenciasAlergenos.ClaveCanonica(termino).ShouldBe(claveEsperada);
    }

    [Theory]
    [InlineData("salsa")]
    [InlineData("harina de trigo")]
    [InlineData("leche de vaca")]
    [InlineData("salsa de soja")]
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
    [InlineData("nuez moscada")]
    [InlineData("Nutmeg")]
    [InlineData("trigo sarraceno")]
    [InlineData("leche de coco")]
    [InlineData("")]
    [InlineData(null)]
    public void ClavesContenidas_Deberia_Devolver_Vacio_Si_No_Hay_Alergenos_O_Es_Una_Exclusion_Conocida(string? termino)
    {
        EquivalenciasAlergenos.ClavesContenidas(termino).ShouldBeEmpty();
    }

    [Fact]
    public void Analizar_Deberia_Distinguir_Categoria_E_Item()
    {
        var categoria = EquivalenciasAlergenos.Analizar("frutos secos");
        categoria.ConceptoExacto.ShouldNotBeNull();
        categoria.ConceptoExacto!.EsCategoria.ShouldBeTrue();

        var item = EquivalenciasAlergenos.Analizar("Almendras");
        item.ConceptoExacto.ShouldNotBeNull();
        item.ConceptoExacto!.EsCategoria.ShouldBeFalse();
        item.ConceptoExacto.Grupo.ShouldBe("frutos_secos");

        EquivalenciasAlergenos.Analizar("salsa de soja").ConceptoExacto.ShouldBeNull();
    }

    [Theory]
    // Mismo concepto en otro idioma o dentro de una frase
    [InlineData("milk", "LECHE DESCREMADA EN POLVO", true)]
    [InlineData("soja", "soybeans", true)]
    [InlineData("Maní", "peanuts", true)]
    [InlineData("camarón", "shrimp", true)]
    // Categoría vigilada: coincide con cualquier ítem del grupo
    [InlineData("frutos secos", "avellanas", true)]
    [InlineData("gluten", "harina de trigo", true)]
    [InlineData("leche", "lactosa", true)]
    // Ítem vigilado: coincide con la categoría general que declare el producto
    [InlineData("avellanas", "nuts", true)]
    [InlineData("almendras", "nuts", true)]
    [InlineData("camarón", "crustaceans", true)]
    [InlineData("lactosa", "milk", true)]
    // Un ítem NO coincide con otros ítems del mismo grupo
    [InlineData("almendras", "avellanas", false)]
    [InlineData("avena", "harina de trigo", false)]
    [InlineData("camarón", "langosta", false)]
    // Un término compuesto solo se compara de forma literal
    [InlineData("salsa de soja", "lecitina de soja", false)]
    [InlineData("leche de vaca", "milk", false)]
    // Exclusiones conocidas
    [InlineData("frutos secos", "nuez moscada", false)]
    [InlineData("gluten", "trigo sarraceno", false)]
    // Grupos distintos
    [InlineData("mani", "nuts", false)]
    [InlineData("gluten", "soybeans", false)]
    [InlineData("sal", "salsa", false)]
    // Entradas nulas
    [InlineData(null, "milk", false)]
    [InlineData("milk", null, false)]
    public void Equivalentes_Deberia_Aplicar_Las_Reglas_De_Categoria_E_Item(
        string? vigilado,
        string? producto,
        bool esperado)
    {
        EquivalenciasAlergenos.Equivalentes(vigilado, producto).ShouldBe(esperado);
    }
}
