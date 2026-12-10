using System.Linq;
using Shouldly;
using Xunit;

namespace SmartPantry.Advertencias;

/// <summary>
/// Casos que evitan falsos positivos por equivalencias demasiado amplias (revisión del PR del #36).
/// </summary>
public class ValidadorAdvertenciasAlimentarias_Equivalencias_Tests
{
    private readonly ValidadorAdvertenciasAlimentarias _validador = new();

    private ResultadoAdvertenciaAlimentaria Evaluar(
        string ingredientes,
        string alergenos,
        string[]? alergenosVigilados = null,
        string[]? ingredientesVigilados = null)
    {
        return _validador.Evaluar(
            new DatosAlimentariosProducto(ingredientes, alergenos),
            alergenosVigilados,
            ingredientesVigilados);
    }

    [Fact]
    public void Almendras_No_Deberian_Coincidir_Con_Avellanas_Pero_Si_Con_El_Alergeno_General_Nuts()
    {
        var resultado = Evaluar("Avellanas, azúcar", "nuts", alergenosVigilados: new[] { "almendras" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Count.ShouldBe(1);
        resultado.Coincidencias[0].TerminoProducto.ShouldBe("nuts");
    }

    [Fact]
    public void Almendras_No_Deberian_Coincidir_Con_Avellanas_Si_El_Producto_Declara_El_Alergeno_Especifico()
    {
        var resultado = Evaluar("Avellanas, azúcar", "hazelnuts", alergenosVigilados: new[] { "almendras" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
    }

    [Fact]
    public void Avena_No_Deberia_Coincidir_Con_Harina_De_Trigo()
    {
        var resultado = Evaluar("Harina de trigo, agua", "wheat", alergenosVigilados: new[] { "avena" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
    }

    [Fact]
    public void Avena_Deberia_Coincidir_Con_El_Alergeno_General_Gluten()
    {
        var resultado = Evaluar("Harina de trigo", "gluten", alergenosVigilados: new[] { "avena" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Select(c => c.TerminoProducto).ShouldBe(new[] { "gluten" });
    }

    [Fact]
    public void Camaron_No_Deberia_Coincidir_Con_Langosta()
    {
        var resultado = Evaluar("Langosta, sal", "lobster", alergenosVigilados: new[] { "camarón" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
    }

    [Fact]
    public void Camaron_Deberia_Coincidir_Con_El_Alergeno_General_Crustaceans()
    {
        var resultado = Evaluar("Langosta, sal", "crustaceans", alergenosVigilados: new[] { "camarón" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Select(c => c.TerminoProducto).ShouldBe(new[] { "crustaceans" });
    }

    [Fact]
    public void Un_Ingrediente_Compuesto_Vigilado_No_Deberia_Expandirse_A_Otros_Productos_Con_Soja()
    {
        var resultado = Evaluar(
            "Lecitina de soja, azúcar",
            "soybeans",
            ingredientesVigilados: new[] { "salsa de soja" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
    }

    [Fact]
    public void Un_Ingrediente_Compuesto_Vigilado_Deberia_Coincidir_De_Forma_Literal()
    {
        var resultado = Evaluar(
            "Salsa de soja, azúcar",
            "soybeans",
            ingredientesVigilados: new[] { "salsa de soja" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Count.ShouldBe(1);
        resultado.Coincidencias[0].TerminoProducto.ShouldBe("Salsa de soja");
    }

    [Fact]
    public void Frutos_Secos_No_Deberian_Coincidir_Con_Nuez_Moscada()
    {
        var resultado = Evaluar("Nuez moscada, sal", "celery", alergenosVigilados: new[] { "frutos secos" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
    }

    [Fact]
    public void Gluten_No_Deberia_Coincidir_Con_Trigo_Sarraceno()
    {
        var resultado = Evaluar("Trigo sarraceno, agua", "buckwheat", alergenosVigilados: new[] { "gluten" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
    }

    [Fact]
    public void La_Categoria_Gluten_Deberia_Coincidir_Con_Cualquier_Cereal_Del_Grupo()
    {
        var resultado = Evaluar("Harina de trigo", "wheat", alergenosVigilados: new[] { "gluten" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Select(c => c.TerminoProducto).ShouldBe(new[] { "Harina de trigo", "wheat" });
    }

    [Fact]
    public void Una_Coincidencia_Literal_Sigue_Avisando_Aunque_El_Producto_Sea_Una_Exclusion_Conocida()
    {
        // Comportamiento deliberado: ante la duda se avisa de más. "leche" aparece como palabra
        // en "leche de coco", así que se informa aunque el producto no sea un lácteo.
        var resultado = Evaluar("Leche de coco, agua", "coconut milk", alergenosVigilados: new[] { "leche" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
    }
}
