using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace SmartPantry.Advertencias;

/// <summary>
/// Funciones puras de normalización, separación y comparación de términos alimentarios.
/// La comparación es solo textual: no traduce ni interpreta significados.
/// </summary>
public static class NormalizadorTerminos
{
    private static readonly Regex NoAlfanumerico = new(
        @"[^\p{L}\p{N}]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex Porcentaje = new(
        @"\d+(?:[.,]\d+)?\s*%",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex PrefijoIdioma = new(
        @"(?<![\p{L}\p{N}])(?:en|es|fr|de|it|pt|nl|ca|pl|ru|sv|da|fi|nb|ja|zh|ar|tr):(?=[\p{L}\p{N}])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static readonly Regex Enfasis = new(@"[_*]", RegexOptions.Compiled);

    private static readonly Regex SeparadorSegmentos = new(@"[,;:()\[\]./|\r\n]+", RegexOptions.Compiled);

    private static readonly Regex EspaciosMultiples = new(@"\s+", RegexOptions.Compiled);

    /// <summary>
    /// Pasa a minúsculas, quita acentos y reemplaza cualquier secuencia de caracteres
    /// que no sean letras o números por un único espacio.
    /// </summary>
    public static string Normalizar(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return string.Empty;
        }

        var descompuesto = valor.Normalize(NormalizationForm.FormD);
        var sinAcentos = new StringBuilder(descompuesto.Length);

        foreach (var caracter in descompuesto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) != UnicodeCategory.NonSpacingMark)
            {
                sinAcentos.Append(caracter);
            }
        }

        var minusculas = sinAcentos.ToString().ToLowerInvariant();
        return NoAlfanumerico.Replace(minusculas, " ").Trim();
    }

    /// <summary>Normaliza y separa el texto en palabras.</summary>
    public static IReadOnlyList<string> Tokenizar(string? valor)
    {
        var normalizado = Normalizar(valor);
        return normalizado.Length == 0 ? Array.Empty<string>() : normalizado.Split(' ');
    }

    /// <summary>
    /// Separa un texto libre de ingredientes o una lista de alérgenos en términos individuales.
    /// Quita porcentajes, marcas de énfasis (_ y *), prefijos de idioma (por ejemplo "en:") y
    /// segmentos sin letras. Conserva el texto original de cada término y elimina duplicados.
    /// </summary>
    public static IReadOnlyList<string> SepararTerminos(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return Array.Empty<string>();
        }

        var limpio = Porcentaje.Replace(texto, " ");
        limpio = Enfasis.Replace(limpio, string.Empty);
        limpio = PrefijoIdioma.Replace(limpio, string.Empty);

        var resultado = new List<string>();
        var vistos = new HashSet<string>(StringComparer.Ordinal);

        foreach (var segmento in SeparadorSegmentos.Split(limpio))
        {
            var termino = EspaciosMultiples.Replace(segmento, " ").Trim();

            if (termino.Length == 0 || !termino.Any(char.IsLetter))
            {
                continue;
            }

            if (vistos.Add(Normalizar(termino)))
            {
                resultado.Add(termino);
            }
        }

        return resultado;
    }

    /// <summary>
    /// Indica si el término vigilado aparece en el término del producto como palabra completa
    /// o como frase de palabras consecutivas. "trigo" está en "harina de trigo", pero "sal"
    /// no está en "salsa". Se tolera el plural simple ("avellana" y "avellanas").
    /// </summary>
    public static bool ContieneComoPalabras(string? terminoProducto, string? terminoVigilado)
    {
        return ContienePalabras(Tokenizar(terminoProducto), Tokenizar(terminoVigilado));
    }

    /// <summary>
    /// Igual que <see cref="ContieneComoPalabras(string?, string?)"/>, pero sobre palabras ya
    /// normalizadas, para no repetir la normalización cuando se comparan muchos pares.
    /// </summary>
    public static bool ContienePalabras(IReadOnlyList<string> producto, IReadOnlyList<string> vigilado)
    {
        if (producto.Count == 0 || vigilado.Count == 0 || vigilado.Count > producto.Count)
        {
            return false;
        }

        for (var inicio = 0; inicio <= producto.Count - vigilado.Count; inicio++)
        {
            var coincide = true;

            for (var i = 0; i < vigilado.Count; i++)
            {
                if (!MismaPalabra(producto[inicio + i], vigilado[i]))
                {
                    coincide = false;
                    break;
                }
            }

            if (coincide)
            {
                return true;
            }
        }

        return false;
    }

    private static bool MismaPalabra(string a, string b)
    {
        return a == b || EsPluralDe(a, b) || EsPluralDe(b, a);
    }

    private static bool EsPluralDe(string singular, string plural)
    {
        return singular.Length >= 3
            && (plural == singular + "s" || plural == singular + "es");
    }
}
