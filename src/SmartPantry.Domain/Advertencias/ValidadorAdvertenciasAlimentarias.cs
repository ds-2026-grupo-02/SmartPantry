using System;
using System.Collections.Generic;
using System.Linq;
using SmartPantry.Preferencias;
using Volo.Abp.DependencyInjection;

namespace SmartPantry.Advertencias;

/// <summary>
/// Servicio de dominio puro (sin HTTP ni EF Core) que contrasta los ingredientes y alérgenos
/// de un producto con lo que el usuario vigila.
///
/// El estado devuelto NUNCA afirma que un producto sea seguro. Con datos faltantes y sin
/// coincidencias el resultado es NoVerificable, y la comparación es solo textual: normaliza
/// mayúsculas, acentos y espacios y usa una tabla acotada de equivalencias español/inglés,
/// pero no interpreta significados.
/// </summary>
public class ValidadorAdvertenciasAlimentarias : ITransientDependency
{
    public ResultadoAdvertenciaAlimentaria Evaluar(
        DatosAlimentariosProducto? producto,
        IEnumerable<string?>? alergenosVigilados,
        IEnumerable<string?>? ingredientesVigilados)
    {
        // Cada término se normaliza y analiza una sola vez, antes de cruzar las listas.
        var terminosIngredientes = AnalizarTerminos(NormalizadorTerminos.SepararTerminos(producto?.Ingredientes));
        var terminosAlergenos = AnalizarTerminos(NormalizadorTerminos.SepararTerminos(producto?.Alergenos));

        var vigiladosAlergenos = DepurarVigilados(alergenosVigilados);
        var vigiladosIngredientes = DepurarVigilados(ingredientesVigilados);

        var coincidencias = new List<CoincidenciaAlimentaria>();
        var vistas = new HashSet<string>(StringComparer.Ordinal);

        Comparar(
            TipoDatoAlimentario.Alergeno,
            vigiladosAlergenos,
            terminosIngredientes,
            terminosAlergenos,
            coincidencias,
            vistas);

        Comparar(
            TipoDatoAlimentario.Ingrediente,
            vigiladosIngredientes,
            terminosIngredientes,
            terminosAlergenos,
            coincidencias,
            vistas);

        var datosIncompletos = terminosIngredientes.Count == 0 || terminosAlergenos.Count == 0;
        var preferenciasConfiguradas = vigiladosAlergenos.Count > 0 || vigiladosIngredientes.Count > 0;

        EstadoAdvertenciaAlimentaria estado;
        if (coincidencias.Count > 0)
        {
            estado = EstadoAdvertenciaAlimentaria.ConAdvertencias;
        }
        else if (datosIncompletos)
        {
            estado = EstadoAdvertenciaAlimentaria.NoVerificable;
        }
        else
        {
            estado = EstadoAdvertenciaAlimentaria.SinCoincidenciasDetectadas;
        }

        return new ResultadoAdvertenciaAlimentaria(
            estado,
            coincidencias,
            datosIncompletos,
            preferenciasConfiguradas);
    }

    public ResultadoAdvertenciaAlimentaria Evaluar(
        DatosAlimentariosProducto? producto,
        PreferenciaUsuario? preferencia)
    {
        return Evaluar(
            producto,
            preferencia?.Alergenos.Select(a => a.Nombre),
            preferencia?.Ingredientes.Select(i => i.Nombre));
    }

    private static IReadOnlyList<TerminoAnalizado> AnalizarTerminos(IEnumerable<string> terminos)
    {
        return terminos.Select(t => EquivalenciasAlergenos.Analizar(t)).ToList();
    }

    private static void Comparar(
        TipoDatoAlimentario tipoVigilado,
        IReadOnlyList<TerminoAnalizado> vigilados,
        IReadOnlyList<TerminoAnalizado> terminosIngredientes,
        IReadOnlyList<TerminoAnalizado> terminosAlergenos,
        List<CoincidenciaAlimentaria> coincidencias,
        HashSet<string> vistas)
    {
        foreach (var vigilado in vigilados)
        {
            CompararConOrigen(
                tipoVigilado, vigilado, TipoDatoAlimentario.Ingrediente,
                terminosIngredientes, coincidencias, vistas);

            CompararConOrigen(
                tipoVigilado, vigilado, TipoDatoAlimentario.Alergeno,
                terminosAlergenos, coincidencias, vistas);
        }
    }

    private static void CompararConOrigen(
        TipoDatoAlimentario tipoVigilado,
        TerminoAnalizado vigilado,
        TipoDatoAlimentario origen,
        IReadOnlyList<TerminoAnalizado> terminosProducto,
        List<CoincidenciaAlimentaria> coincidencias,
        HashSet<string> vistas)
    {
        foreach (var termino in terminosProducto)
        {
            if (!Coincide(termino, vigilado))
            {
                continue;
            }

            var clave = $"{tipoVigilado}|{vigilado.Normalizado}|{origen}|{termino.Normalizado}";

            if (vistas.Add(clave))
            {
                coincidencias.Add(new CoincidenciaAlimentaria(
                    tipoVigilado,
                    vigilado.Original,
                    origen,
                    termino.Original));
            }
        }
    }

    private static bool Coincide(TerminoAnalizado producto, TerminoAnalizado vigilado)
    {
        return NormalizadorTerminos.ContienePalabras(producto.Tokens, vigilado.Tokens)
            || EquivalenciasAlergenos.Equivalentes(vigilado, producto);
    }

    private static IReadOnlyList<TerminoAnalizado> DepurarVigilados(IEnumerable<string?>? valores)
    {
        var resultado = new List<TerminoAnalizado>();

        if (valores == null)
        {
            return resultado;
        }

        var vistos = new HashSet<string>(StringComparer.Ordinal);

        foreach (var valor in valores)
        {
            var analizado = EquivalenciasAlergenos.Analizar(valor);

            if (analizado.Normalizado.Length == 0)
            {
                continue;
            }

            if (vistos.Add(analizado.Normalizado))
            {
                resultado.Add(analizado);
            }
        }

        return resultado;
    }
}
