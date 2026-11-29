using System;
using Shouldly;
using SmartPantry.Preferencias;
using Xunit;

namespace SmartPantry.Advertencias;

public class ValidadorAdvertenciasAlimentarias_Tests
{
    private const string IngredientesNutella =
        "AZÚCAR, ACEITE VEGETAL, AVELLANAS (13%), LECHE DESCREMADA EN POLVO (8,7%), " +
        "CACAO MAGRO EN POLVO7,4%), EMULSIONANTE: LECITINA, " +
        "SABORIZANTE IDENTICO AL NATURAL: VAINILLINA";

    private const string AlergenosNutella = "milk, nuts, soybeans";

    private readonly ValidadorAdvertenciasAlimentarias _validador = new();

    private static DatosAlimentariosProducto Nutella() => new(IngredientesNutella, AlergenosNutella);

    private ResultadoAdvertenciaAlimentaria Evaluar(
        DatosAlimentariosProducto? producto,
        string[]? alergenos = null,
        string[]? ingredientes = null)
    {
        return _validador.Evaluar(producto, alergenos, ingredientes);
    }

    // ---------- Con advertencias ----------

    [Fact]
    public void Alergeno_Leche_Deberia_Coincidir_Con_El_Ingrediente_Y_Con_El_Alergeno_Milk()
    {
        var resultado = Evaluar(Nutella(), alergenos: new[] { "leche" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.DatosIncompletos.ShouldBeFalse();
        resultado.PreferenciasConfiguradas.ShouldBeTrue();
        resultado.Coincidencias.Count.ShouldBe(2);

        resultado.Coincidencias.ShouldContain(c =>
            c.TipoVigilado == TipoDatoAlimentario.Alergeno
            && c.TerminoVigilado == "leche"
            && c.OrigenProducto == TipoDatoAlimentario.Ingrediente
            && c.TerminoProducto == "LECHE DESCREMADA EN POLVO");

        resultado.Coincidencias.ShouldContain(c =>
            c.TipoVigilado == TipoDatoAlimentario.Alergeno
            && c.OrigenProducto == TipoDatoAlimentario.Alergeno
            && c.TerminoProducto == "milk");
    }

    [Fact]
    public void Alergeno_Soja_Deberia_Coincidir_Solo_Por_Equivalencia_Con_Soybeans()
    {
        var resultado = Evaluar(Nutella(), alergenos: new[] { "soja" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Count.ShouldBe(1);
        resultado.Coincidencias[0].OrigenProducto.ShouldBe(TipoDatoAlimentario.Alergeno);
        resultado.Coincidencias[0].TerminoProducto.ShouldBe("soybeans");
    }

    [Fact]
    public void Alergeno_Frutos_Secos_Deberia_Coincidir_Con_Avellanas_Y_Con_Nuts()
    {
        var resultado = Evaluar(Nutella(), alergenos: new[] { "frutos secos" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Count.ShouldBe(2);
        resultado.Coincidencias.ShouldContain(c => c.TerminoProducto == "AVELLANAS");
        resultado.Coincidencias.ShouldContain(c => c.TerminoProducto == "nuts");
    }

    [Fact]
    public void Ingrediente_Avellanas_Deberia_Coincidir_Con_El_Ingrediente_Y_Con_Nuts()
    {
        var resultado = Evaluar(Nutella(), ingredientes: new[] { "avellanas" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Count.ShouldBe(2);
        resultado.Coincidencias.ShouldContain(c =>
            c.TipoVigilado == TipoDatoAlimentario.Ingrediente
            && c.OrigenProducto == TipoDatoAlimentario.Ingrediente
            && c.TerminoProducto == "AVELLANAS");
    }

    [Fact]
    public void Deberia_Tolerar_El_Singular_Cuando_El_Producto_Declara_El_Plural()
    {
        var resultado = Evaluar(Nutella(), ingredientes: new[] { "avellana" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
    }

    [Fact]
    public void Deberia_Ignorar_Mayusculas_Acentos_Y_Espacios_Del_Termino_Vigilado()
    {
        var resultado = Evaluar(Nutella(), alergenos: new[] { "  LÉCHE  " });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
    }

    [Fact]
    public void Deberia_Encontrar_El_Termino_Vigilado_Dentro_De_Un_Ingrediente_Con_Porcentaje()
    {
        var producto = new DatosAlimentariosProducto("Harina de Trigo (gluten) 20%, sal", "gluten");

        var resultado = Evaluar(producto, alergenos: new[] { "trigo" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.ShouldContain(c => c.TerminoProducto == "Harina de Trigo");
        resultado.Coincidencias.ShouldContain(c => c.OrigenProducto == TipoDatoAlimentario.Alergeno);
    }

    [Fact]
    public void Deberia_Coincidir_Un_Alergeno_Vigilado_En_Espanol_Con_Uno_Declarado_En_Ingles()
    {
        var producto = new DatosAlimentariosProducto("Agua", "peanuts");

        var resultado = Evaluar(producto, alergenos: new[] { "Maní" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Count.ShouldBe(1);
        resultado.Coincidencias[0].TerminoVigilado.ShouldBe("Maní");
        resultado.Coincidencias[0].OrigenProducto.ShouldBe(TipoDatoAlimentario.Alergeno);
    }

    [Fact]
    public void Deberia_Cruzar_Un_Alergeno_Vigilado_Con_Los_Ingredientes_Del_Producto()
    {
        var producto = new DatosAlimentariosProducto("Maní tostado, sal", "peanuts");

        var resultado = Evaluar(producto, alergenos: new[] { "maní" });

        resultado.Coincidencias.ShouldContain(c =>
            c.TipoVigilado == TipoDatoAlimentario.Alergeno
            && c.OrigenProducto == TipoDatoAlimentario.Ingrediente
            && c.TerminoProducto == "Maní tostado");
    }

    [Fact]
    public void Deberia_Cruzar_Un_Ingrediente_Vigilado_Con_Los_Alergenos_Del_Producto()
    {
        var producto = new DatosAlimentariosProducto("Agua, azúcar", "milk");

        var resultado = Evaluar(producto, ingredientes: new[] { "leche" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.ShouldContain(c =>
            c.TipoVigilado == TipoDatoAlimentario.Ingrediente
            && c.OrigenProducto == TipoDatoAlimentario.Alergeno
            && c.TerminoProducto == "milk");
    }

    [Fact]
    public void Deberia_Devolver_Todas_Las_Coincidencias_Cuando_Se_Vigilan_Varios_Terminos()
    {
        var resultado = Evaluar(
            Nutella(),
            alergenos: new[] { "leche", "soja" },
            ingredientes: new[] { "avellanas" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.Coincidencias.Count.ShouldBe(5);
    }

    [Fact]
    public void No_Deberia_Repetir_Coincidencias_Cuando_El_Usuario_Vigila_El_Mismo_Termino_Dos_Veces()
    {
        var una = Evaluar(Nutella(), alergenos: new[] { "leche" });
        var duplicado = Evaluar(Nutella(), alergenos: new[] { "leche", "LECHE " });

        duplicado.Coincidencias.Count.ShouldBe(una.Coincidencias.Count);
    }

    // ---------- Sin coincidencias detectadas ----------

    [Theory]
    [InlineData("gluten")]
    [InlineData("maní")]
    [InlineData("huevo")]
    [InlineData("pescado")]
    [InlineData("crustáceos")]
    [InlineData("sulfitos")]
    [InlineData("lupino")]
    public void Alergeno_Ausente_Con_Datos_Completos_Deberia_Dar_Sin_Coincidencias(string alergeno)
    {
        var resultado = Evaluar(Nutella(), alergenos: new[] { alergeno });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
        resultado.Coincidencias.ShouldBeEmpty();
        resultado.DatosIncompletos.ShouldBeFalse();
        resultado.PreferenciasConfiguradas.ShouldBeTrue();
    }

    [Theory]
    [InlineData("sal")]
    [InlineData("harina")]
    [InlineData("aceite de palma")]
    [InlineData("miel")]
    public void Ingrediente_Ausente_Con_Datos_Completos_Deberia_Dar_Sin_Coincidencias(string ingrediente)
    {
        var resultado = Evaluar(Nutella(), ingredientes: new[] { ingrediente });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
        resultado.Coincidencias.ShouldBeEmpty();
    }

    [Fact]
    public void Sal_No_Deberia_Coincidir_Con_Salsa()
    {
        var producto = new DatosAlimentariosProducto("Salsa de tomate", "celery");

        var resultado = Evaluar(producto, ingredientes: new[] { "sal" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
    }

    [Fact]
    public void Mani_No_Deberia_Coincidir_Con_Frutos_Secos()
    {
        var producto = new DatosAlimentariosProducto("Agua", "nuts");

        var resultado = Evaluar(producto, alergenos: new[] { "maní" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
    }

    // ---------- Preferencias vacías ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Sin_Preferencias_Y_Con_Datos_Completos_Deberia_Dar_Sin_Coincidencias_Y_Marcar_Que_No_Hay_Preferencias(string? vacio)
    {
        var resultado = Evaluar(Nutella(), alergenos: new[] { vacio! }, ingredientes: new[] { vacio! });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
        resultado.PreferenciasConfiguradas.ShouldBeFalse();
        resultado.Coincidencias.ShouldBeEmpty();
    }

    [Fact]
    public void Con_Listas_Vigiladas_Nulas_Deberia_Dar_Sin_Coincidencias_Y_Marcar_Que_No_Hay_Preferencias()
    {
        var resultado = Evaluar(Nutella());

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
        resultado.PreferenciasConfiguradas.ShouldBeFalse();
    }

    [Fact]
    public void Sin_Preferencias_Y_Con_Datos_Faltantes_Deberia_Ser_No_Verificable()
    {
        var resultado = Evaluar(new DatosAlimentariosProducto(null, "milk"));

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.NoVerificable);
        resultado.PreferenciasConfiguradas.ShouldBeFalse();
        resultado.DatosIncompletos.ShouldBeTrue();
    }

    // ---------- Datos faltantes ----------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("; ,")]
    [InlineData("50%")]
    public void Sin_Ingredientes_Y_Sin_Coincidencias_Deberia_Ser_No_Verificable(string? ingredientes)
    {
        var producto = new DatosAlimentariosProducto(ingredientes, "milk");

        var resultado = Evaluar(producto, alergenos: new[] { "gluten" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.NoVerificable);
        resultado.DatosIncompletos.ShouldBeTrue();
        resultado.Coincidencias.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(",")]
    public void Sin_Alergenos_Y_Sin_Coincidencias_Deberia_Ser_No_Verificable(string? alergenos)
    {
        var producto = new DatosAlimentariosProducto("Harina de trigo", alergenos);

        var resultado = Evaluar(producto, alergenos: new[] { "soja" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.NoVerificable);
        resultado.DatosIncompletos.ShouldBeTrue();
    }

    [Fact]
    public void Sin_Ingredientes_Ni_Alergenos_Deberia_Ser_No_Verificable()
    {
        var resultado = Evaluar(new DatosAlimentariosProducto(null, null), alergenos: new[] { "gluten" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.NoVerificable);
        resultado.DatosIncompletos.ShouldBeTrue();
    }

    [Fact]
    public void Con_Datos_Faltantes_Y_Una_Coincidencia_Deberia_Dar_Advertencia_Marcando_Datos_Incompletos()
    {
        var producto = new DatosAlimentariosProducto(null, "milk");

        var resultado = Evaluar(producto, alergenos: new[] { "leche" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.DatosIncompletos.ShouldBeTrue();
        resultado.Coincidencias.Count.ShouldBe(1);
    }

    [Fact]
    public void Con_Alergenos_Faltantes_Pero_Ingrediente_Coincidente_Deberia_Dar_Advertencia()
    {
        var resultado = Evaluar(
            new DatosAlimentariosProducto(IngredientesNutella, null),
            alergenos: new[] { "leche" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.DatosIncompletos.ShouldBeTrue();
    }

    [Fact]
    public void Con_Alergenos_Faltantes_Y_Sin_Coincidencia_En_Los_Ingredientes_Deberia_Ser_No_Verificable()
    {
        var resultado = Evaluar(
            new DatosAlimentariosProducto(IngredientesNutella, null),
            alergenos: new[] { "gluten" });

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.NoVerificable);
    }

    [Fact]
    public void Nunca_Deberia_Dar_Sin_Coincidencias_Cuando_Faltan_Datos_Del_Producto()
    {
        var faltantes = new string?[] { null, "", "   ", "; ,", "50%" };
        var vigilados = new[] { "gluten", "leche", "sal", "soja", "avellanas" };

        foreach (var faltante in faltantes)
        {
            foreach (var vigilado in vigilados)
            {
                // Faltan los ingredientes
                Evaluar(new DatosAlimentariosProducto(faltante, "milk"), new[] { vigilado }, new[] { vigilado })
                    .Estado.ShouldNotBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);

                // Faltan los alérgenos
                Evaluar(new DatosAlimentariosProducto("Agua", faltante), new[] { vigilado }, new[] { vigilado })
                    .Estado.ShouldNotBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);

                // Faltan ambos
                Evaluar(new DatosAlimentariosProducto(faltante, faltante), new[] { vigilado }, new[] { vigilado })
                    .Estado.ShouldNotBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
            }
        }
    }

    // ---------- Entradas nulas ----------

    [Fact]
    public void Con_Producto_Nulo_Deberia_Ser_No_Verificable_Sin_Lanzar_Excepcion()
    {
        var resultado = _validador.Evaluar(null, new[] { "leche" }, null);

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.NoVerificable);
        resultado.DatosIncompletos.ShouldBeTrue();
    }

    [Fact]
    public void Deberia_Ignorar_Elementos_Nulos_O_Vacios_En_Las_Listas_Vigiladas()
    {
        var resultado = Evaluar(Nutella(), alergenos: new string?[] { null, "", "  ", "leche" }!);

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.PreferenciasConfiguradas.ShouldBeTrue();
    }

    // ---------- Sobrecarga con PreferenciaUsuario ----------

    [Fact]
    public void Con_Una_PreferenciaUsuario_Deberia_Usar_Sus_Alergenos_E_Ingredientes()
    {
        var preferencia = new PreferenciaUsuario(Guid.NewGuid(), Guid.NewGuid());
        preferencia.Actualizar(new[] { "leche" }, new[] { "avellanas" }, true);

        var resultado = _validador.Evaluar(Nutella(), preferencia);

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.ConAdvertencias);
        resultado.PreferenciasConfiguradas.ShouldBeTrue();
        resultado.Coincidencias.ShouldContain(c =>
            c.TipoVigilado == TipoDatoAlimentario.Alergeno && c.TerminoVigilado == "leche");
        resultado.Coincidencias.ShouldContain(c =>
            c.TipoVigilado == TipoDatoAlimentario.Ingrediente && c.TerminoVigilado == "avellanas");
    }

    [Fact]
    public void Con_Una_PreferenciaUsuario_Vacia_Deberia_Marcar_Que_No_Hay_Preferencias()
    {
        var preferencia = new PreferenciaUsuario(Guid.NewGuid(), Guid.NewGuid());

        var resultado = _validador.Evaluar(Nutella(), preferencia);

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
        resultado.PreferenciasConfiguradas.ShouldBeFalse();
    }

    [Fact]
    public void Con_Una_PreferenciaUsuario_Nula_Deberia_Comportarse_Como_Sin_Preferencias()
    {
        var resultado = _validador.Evaluar(Nutella(), null);

        resultado.Estado.ShouldBe(EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas);
        resultado.PreferenciasConfiguradas.ShouldBeFalse();
    }
}
