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
        var terminosIngredientes = NormalizadorTerminos.SepararTerminos(producto?.Ingredientes);
        var terminosAlergenos = NormalizadorTerminos.SepararTerminos(producto?.Alergenos);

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

    private static void Comparar(
        TipoDatoAlimentario tipoVigilado,
        IReadOnlyList<string> vigilados,
        IReadOnlyList<string> terminosIngredientes,
        IReadOnlyList<string> terminosAlergenos,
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
        string vigilado,
        TipoDatoAlimentario origen,
        IReadOnlyList<string> terminosProducto,
        List<CoincidenciaAlimentaria> coincidencias,
        HashSet<string> vistas)
    {
        foreach (var termino in terminosProducto)
        {
            if (!Coincide(termino, vigilado))
            {
                continue;
            }

            var clave = $"{tipoVigilado}|{NormalizadorTerminos.Normalizar(vigilado)}|{origen}|{NormalizadorTerminos.Normalizar(termino)}";

            if (vistas.Add(clave))
            {
                coincidencias.Add(new CoincidenciaAlimentaria(tipoVigilado, vigilado, origen, termino));
            }
        }
    }

    private static bool Coincide(string terminoProducto, string terminoVigilado)
    {
        return NormalizadorTerminos.ContieneComoPalabras(terminoProducto, terminoVigilado)
            || EquivalenciasAlergenos.Equivalentes(terminoVigilado, terminoProducto);
    }

    private static IReadOnlyList<string> DepurarVigilados(IEnumerable<string?>? valores)
    {
        var resultado = new List<string>();

        if (valores == null)
        {
            return resultado;
        }

        var vistos = new HashSet<string>(StringComparer.Ordinal);

        foreach (var valor in valores)
        {
            var normalizado = NormalizadorTerminos.Normalizar(valor);

            if (normalizado.Length == 0)
            {
                continue;
            }

            if (vistos.Add(normalizado))
            {
                resultado.Add(valor!.Trim());
            }
        }

        return resultado;
    }
}
