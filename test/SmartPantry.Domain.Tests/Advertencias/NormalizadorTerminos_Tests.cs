using System.Linq;
using Shouldly;
using Xunit;

namespace SmartPantry.Advertencias;

public class NormalizadorTerminos_Tests
{
    [Theory]
    [InlineData("Maní", "mani")]
    [InlineData("MANÍ", "mani")]
    [InlineData("  Harina   de  Trigo ", "harina de trigo")]
    [InlineData("Piña", "pina")]
    [InlineData("Pingüino", "pinguino")]
    [InlineData("Azúcar", "azucar")]
    [InlineData("Crustáceos", "crustaceos")]
    [InlineData("sesame-seeds", "sesame seeds")]
    [InlineData("a,b;c", "a b c")]
    public void Normalizar_Deberia_Quitar_Acentos_Mayusculas_Y_Separadores(string entrada, string esperado)
    {
        NormalizadorTerminos.Normalizar(entrada).ShouldBe(esperado);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("%%%")]
    public void Normalizar_Deberia_Devolver_Vacio_Para_Entradas_Sin_Contenido(string? entrada)
    {
        NormalizadorTerminos.Normalizar(entrada).ShouldBe(string.Empty);
    }

    [Fact]
    public void Tokenizar_Deberia_Separar_En_Palabras_Normalizadas()
    {
        NormalizadorTerminos.Tokenizar("Harina de TRIGO").ToArray()
            .ShouldBe(new[] { "harina", "de", "trigo" });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Tokenizar_Deberia_Devolver_Lista_Vacia_Para_Entradas_Sin_Contenido(string? entrada)
    {
        NormalizadorTerminos.Tokenizar(entrada).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("harina de trigo", "trigo", true)]
    [InlineData("LECHE DESCREMADA EN POLVO", "leche", true)]
    [InlineData("mezcla de frutos secos", "frutos secos", true)]
    [InlineData("sal", "sal", true)]
    [InlineData("Maní tostado", "MANI", true)]
    [InlineData("AVELLANAS", "avellana", true)]
    [InlineData("avellana", "avellanas", true)]
    [InlineData("sales minerales", "sal", true)]
    [InlineData("salsa", "sal", false)]
    [InlineData("manitas", "mani", false)]
    [InlineData("frutos secos", "secos frutos", false)]
    [InlineData("frutos", "frutos secos", false)]
    [InlineData("", "sal", false)]
    [InlineData("sal", "", false)]
    [InlineData(null, "sal", false)]
    [InlineData("sal", null, false)]
    public void ContieneComoPalabras_Deberia_Comparar_Por_Palabras_Completas(
        string? terminoProducto,
        string? terminoVigilado,
        bool esperado)
    {
        NormalizadorTerminos.ContieneComoPalabras(terminoProducto, terminoVigilado).ShouldBe(esperado);
    }

    [Fact]
    public void SepararTerminos_Deberia_Limpiar_Un_Texto_Real_De_Ingredientes()
    {
        const string texto =
            "AZÚCAR, ACEITE VEGETAL, AVELLANAS (13%), LECHE DESCREMADA EN POLVO (8,7%), " +
            "CACAO MAGRO EN POLVO7,4%), EMULSIONANTE: LECITINA, " +
            "SABORIZANTE IDENTICO AL NATURAL: VAINILLINA";

        NormalizadorTerminos.SepararTerminos(texto).ToArray().ShouldBe(new[]
        {
            "AZÚCAR",
            "ACEITE VEGETAL",
            "AVELLANAS",
            "LECHE DESCREMADA EN POLVO",
            "CACAO MAGRO EN POLVO",
            "EMULSIONANTE",
            "LECITINA",
            "SABORIZANTE IDENTICO AL NATURAL",
            "VAINILLINA"
        });
    }

    [Fact]
    public void SepararTerminos_Deberia_Quitar_Prefijos_De_Idioma()
    {
        NormalizadorTerminos.SepararTerminos("en:milk, en:nuts").ToArray()
            .ShouldBe(new[] { "milk", "nuts" });
    }

    [Fact]
    public void SepararTerminos_Deberia_Aceptar_Alergenos_Sin_Prefijo()
    {
        NormalizadorTerminos.SepararTerminos("milk, nuts, soybeans").ToArray()
            .ShouldBe(new[] { "milk", "nuts", "soybeans" });
    }

    [Fact]
    public void SepararTerminos_Deberia_Quitar_Marcas_De_Enfasis()
    {
        NormalizadorTerminos.SepararTerminos("_leche_ en polvo").ToArray()
            .ShouldBe(new[] { "leche en polvo" });
    }

    [Fact]
    public void SepararTerminos_Deberia_Conservar_Codigos_Como_E322_Y_E150d()
    {
        NormalizadorTerminos.SepararTerminos("E322, E150d").ToArray()
            .ShouldBe(new[] { "E322", "E150d" });
    }

    [Fact]
    public void SepararTerminos_Deberia_Separar_Por_Punto_Y_Coma_Y_Saltos_De_Linea()
    {
        NormalizadorTerminos.SepararTerminos("Leche; Huevo\nSal").ToArray()
            .ShouldBe(new[] { "Leche", "Huevo", "Sal" });
    }

    [Fact]
    public void SepararTerminos_Deberia_Colapsar_Espacios_Internos_Y_Conservar_El_Texto_Original()
    {
        NormalizadorTerminos.SepararTerminos("Maní tostado;  Huevo   en polvo").ToArray()
            .ShouldBe(new[] { "Maní tostado", "Huevo en polvo" });
    }

    [Fact]
    public void SepararTerminos_Deberia_Eliminar_Duplicados_Ignorando_Mayusculas()
    {
        NormalizadorTerminos.SepararTerminos("Sal, SAL, sal").ToArray()
            .ShouldBe(new[] { "Sal" });
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("100%, 12,5%")]
    [InlineData(", ; ,")]
    [InlineData("(), []")]
    public void SepararTerminos_Deberia_Devolver_Vacio_Si_No_Hay_Terminos_Con_Letras(string? texto)
    {
        NormalizadorTerminos.SepararTerminos(texto).ShouldBeEmpty();
    }

    [Fact]
    public void SepararTerminos_Deberia_Quitar_El_Porcentaje_De_Un_Ingrediente()
    {
        NormalizadorTerminos.SepararTerminos("AVELLANAS (13%)").ToArray()
            .ShouldBe(new[] { "AVELLANAS" });
    }
}
