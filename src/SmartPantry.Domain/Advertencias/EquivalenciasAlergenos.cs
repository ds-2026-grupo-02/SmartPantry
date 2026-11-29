using System;
using System.Collections.Generic;
using System.Linq;

namespace SmartPantry.Advertencias;

/// <summary>
/// Tabla acotada de equivalencias español/inglés para los alérgenos de declaración obligatoria.
/// No es un diccionario completo.
///
/// Cada grupo tiene una CATEGORÍA general (por ejemplo "frutos secos") y, a veces, ÍTEMS
/// específicos (por ejemplo "almendra"). Las reglas son:
/// - Si el usuario vigila la categoría, coincide con cualquier dato del producto de ese grupo.
/// - Si el usuario vigila un ítem, coincide con ese mismo ítem (en otro idioma) o con la
///   categoría general que declare el producto, pero NO con otros ítems del grupo
///   ("almendras" no coincide con "avellanas").
/// - La equivalencia solo se aplica si lo que escribió el usuario es exactamente un término
///   conocido. Un término compuesto ("salsa de soja") se compara solo de forma literal.
/// Ante la duda se avisa de más antes que de menos.
/// </summary>
public static class EquivalenciasAlergenos
{
    private sealed record DefinicionGrupo(
        string Clave,
        string[] Categoria,
        IReadOnlyDictionary<string, string[]> Items,
        string[] Exclusiones);

    private sealed record ConceptoPreparado(
        ConceptoAlimentario Concepto,
        IReadOnlyList<IReadOnlyList<string>> Sinonimos);

    private sealed record GrupoPreparado(
        string Clave,
        IReadOnlyList<ConceptoPreparado> Conceptos,
        IReadOnlyList<IReadOnlyList<string>> Exclusiones);

    private static readonly IReadOnlyDictionary<string, string[]> SinItems =
        new Dictionary<string, string[]>();

    private static readonly string[] SinExclusiones = Array.Empty<string>();

    private static readonly DefinicionGrupo[] Definiciones =
    {
        new("gluten",
            new[] { "gluten", "cereales con gluten", "cereals containing gluten" },
            new Dictionary<string, string[]>
            {
                ["trigo"] = new[] { "trigo", "wheat" },
                ["cebada"] = new[] { "cebada", "barley" },
                ["centeno"] = new[] { "centeno", "rye" },
                ["avena"] = new[] { "avena", "oats", "oat" },
                ["espelta"] = new[] { "espelta", "spelt" },
                ["kamut"] = new[] { "kamut" },
                ["malta"] = new[] { "malta", "malt" }
            },
            new[] { "trigo sarraceno", "buckwheat" }),

        new("crustaceos",
            new[] { "crustaceos", "crustaceo", "crustaceans", "crustacean" },
            new Dictionary<string, string[]>
            {
                ["camaron"] = new[] { "camaron", "camarones", "shrimp", "prawn", "prawns" },
                ["langostino"] = new[] { "langostino", "langostinos" },
                ["cangrejo"] = new[] { "cangrejo", "cangrejos", "crab", "crabs" },
                ["langosta"] = new[] { "langosta", "langostas", "lobster", "lobsters" }
            },
            SinExclusiones),

        new("huevo", new[] { "huevo", "huevos", "egg", "eggs" }, SinItems, SinExclusiones),

        new("pescado", new[] { "pescado", "pescados", "fish" }, SinItems, SinExclusiones),

        new("mani",
            new[] { "mani", "cacahuete", "cacahuetes", "cacahuate", "cacahuates", "peanut", "peanuts" },
            SinItems,
            SinExclusiones),

        new("soja", new[] { "soja", "soya", "soy", "soybean", "soybeans" }, SinItems, SinExclusiones),

        new("leche",
            new[] { "leche", "lacteo", "lacteos", "milk", "dairy" },
            new Dictionary<string, string[]>
            {
                ["lactosa"] = new[] { "lactosa", "lactose" },
                ["caseina"] = new[] { "caseina", "casein" },
                ["suero"] = new[] { "lactosuero", "whey" }
            },
            new[] { "leche de coco", "coconut milk" }),

        new("frutos_secos",
            new[] { "frutos secos", "fruto seco", "nuts", "tree nuts" },
            new Dictionary<string, string[]>
            {
                ["almendra"] = new[] { "almendra", "almendras", "almond", "almonds" },
                ["avellana"] = new[] { "avellana", "avellanas", "hazelnut", "hazelnuts" },
                ["nuez"] = new[] { "nuez", "nueces", "walnut", "walnuts" },
                ["pistacho"] = new[] { "pistacho", "pistachos", "pistachio", "pistachios" },
                ["anacardo"] = new[] { "anacardo", "anacardos", "cashew", "cashews" },
                ["pecana"] = new[] { "pecana", "pecanas", "pecan", "pecans" },
                ["macadamia"] = new[] { "macadamia", "macadamias" }
            },
            new[] { "nuez moscada", "nutmeg" }),

        new("apio", new[] { "apio", "celery" }, SinItems, SinExclusiones),

        new("mostaza", new[] { "mostaza", "mustard" }, SinItems, SinExclusiones),

        new("sesamo", new[] { "sesamo", "ajonjoli", "sesame", "sesame seeds" }, SinItems, SinExclusiones),

        new("sulfitos",
            new[]
            {
                "sulfitos", "anhidrido sulfuroso", "dioxido de azufre", "sulphites", "sulfites",
                "sulphur dioxide and sulphites", "sulfur dioxide and sulfites"
            },
            SinItems,
            SinExclusiones),

        new("altramuces", new[] { "altramuces", "altramuz", "lupino", "lupin" }, SinItems, SinExclusiones),

        new("moluscos",
            new[]
            {
                "moluscos", "molusco", "calamar", "calamares", "mejillon", "mejillones", "almejas",
                "ostras", "pulpo", "molluscs", "mussels", "squid", "clams", "oysters", "octopus"
            },
            SinItems,
            SinExclusiones)
    };

    // Se prepara una sola vez: sinónimos ya tokenizados y normalizados.
    private static readonly IReadOnlyList<GrupoPreparado> Grupos = Preparar();

    private static readonly IReadOnlyDictionary<string, ConceptoAlimentario> ConceptosExactos = IndexarExactos();

    private static List<GrupoPreparado> Preparar()
    {
        var grupos = new List<GrupoPreparado>();

        foreach (var definicion in Definiciones)
        {
            var conceptos = new List<ConceptoPreparado>
            {
                new(
                    new ConceptoAlimentario(definicion.Clave, definicion.Clave, true),
                    TokenizarFrases(definicion.Categoria))
            };

            foreach (var item in definicion.Items)
            {
                conceptos.Add(new ConceptoPreparado(
                    new ConceptoAlimentario(definicion.Clave, item.Key, false),
                    TokenizarFrases(item.Value)));
            }

            grupos.Add(new GrupoPreparado(
                definicion.Clave,
                conceptos,
                TokenizarFrases(definicion.Exclusiones)));
        }

        return grupos;
    }

    private static IReadOnlyList<IReadOnlyList<string>> TokenizarFrases(IEnumerable<string> frases)
    {
        return frases
            .Select(f => NormalizadorTerminos.Tokenizar(f))
            .Where(tokens => tokens.Count > 0)
            .ToList();
    }

    private static Dictionary<string, ConceptoAlimentario> IndexarExactos()
    {
        var indice = new Dictionary<string, ConceptoAlimentario>(StringComparer.Ordinal);

        foreach (var grupo in Grupos)
        {
            foreach (var concepto in grupo.Conceptos)
            {
                foreach (var sinonimo in concepto.Sinonimos)
                {
                    indice.TryAdd(string.Join(' ', sinonimo), concepto.Concepto);
                }
            }
        }

        return indice;
    }

    /// <summary>
    /// Normaliza, tokeniza y detecta los conceptos de un término. Conviene llamarlo una sola vez
    /// por término y reutilizar el resultado.
    /// </summary>
    public static TerminoAnalizado Analizar(string? termino)
    {
        var tokens = NormalizadorTerminos.Tokenizar(termino);
        var normalizado = string.Join(' ', tokens);
        var conceptos = new List<ConceptoAlimentario>();

        if (tokens.Count > 0)
        {
            foreach (var grupo in Grupos)
            {
                var tokensDelGrupo = QuitarFrases(tokens, grupo.Exclusiones);

                foreach (var concepto in grupo.Conceptos)
                {
                    if (concepto.Sinonimos.Any(s => NormalizadorTerminos.ContienePalabras(tokensDelGrupo, s)))
                    {
                        conceptos.Add(concepto.Concepto);
                    }
                }
            }
        }

        ConceptosExactos.TryGetValue(normalizado, out var exacto);

        return new TerminoAnalizado((termino ?? string.Empty).Trim(), normalizado, tokens, conceptos, exacto);
    }

    /// <summary>
    /// Devuelve la clave del grupo si el término completo es exactamente un sinónimo conocido
    /// (de la categoría o de un ítem), o null. "milk" devuelve "leche"; "salsa de soja" devuelve null.
    /// </summary>
    public static string? ClaveCanonica(string? termino)
    {
        return Analizar(termino).ConceptoExacto?.Grupo;
    }

    /// <summary>
    /// Devuelve las claves de los grupos cuyos sinónimos aparecen dentro del término como palabra
    /// o frase completa. "lecitina de soja" devuelve "soja"; "nuez moscada" no devuelve nada.
    /// </summary>
    public static IReadOnlyCollection<string> ClavesContenidas(string? termino)
    {
        return Analizar(termino).Conceptos
            .Select(c => c.Grupo)
            .Distinct()
            .ToList();
    }

    /// <summary>
    /// True si el término vigilado (que debe ser exactamente un término conocido) es equivalente
    /// al del producto según las reglas de la tabla.
    /// </summary>
    public static bool Equivalentes(TerminoAnalizado vigilado, TerminoAnalizado producto)
    {
        var vigiladoExacto = vigilado.ConceptoExacto;

        if (vigiladoExacto == null)
        {
            return false;
        }

        foreach (var concepto in producto.Conceptos)
        {
            if (concepto.Grupo != vigiladoExacto.Grupo)
            {
                continue;
            }

            // Se vigila la categoría: cualquier dato del grupo coincide.
            if (vigiladoExacto.EsCategoria)
            {
                return true;
            }

            // Se vigila un ítem y el producto declara la categoría general del grupo.
            if (concepto.EsCategoria)
            {
                return true;
            }

            // Se vigila un ítem y el producto declara ese mismo ítem (por ejemplo en otro idioma).
            if (concepto.Clave == vigiladoExacto.Clave)
            {
                return true;
            }
        }

        return false;
    }

    public static bool Equivalentes(string? terminoVigilado, string? terminoProducto)
    {
        return Equivalentes(Analizar(terminoVigilado), Analizar(terminoProducto));
    }

    private static IReadOnlyList<string> QuitarFrases(
        IReadOnlyList<string> tokens,
        IReadOnlyList<IReadOnlyList<string>> frases)
    {
        if (frases.Count == 0)
        {
            return tokens;
        }

        var resultado = tokens.ToList();

        foreach (var frase in frases)
        {
            var indice = IndiceDe(resultado, frase);

            while (indice >= 0)
            {
                resultado.RemoveRange(indice, frase.Count);
                indice = IndiceDe(resultado, frase);
            }
        }

        return resultado;
    }

    private static int IndiceDe(List<string> tokens, IReadOnlyList<string> frase)
    {
        for (var inicio = 0; inicio <= tokens.Count - frase.Count; inicio++)
        {
            var coincide = true;

            for (var i = 0; i < frase.Count; i++)
            {
                if (tokens[inicio + i] != frase[i])
                {
                    coincide = false;
                    break;
                }
            }

            if (coincide)
            {
                return inicio;
            }
        }

        return -1;
    }
}
