using System;
using System.Collections.Generic;
using System.Linq;

namespace SmartPantry.Advertencias;

/// <summary>
/// Tabla acotada de equivalencias español/inglés para los alérgenos de declaración obligatoria.
/// No es un diccionario completo: solo evita que "soja" no coincida con "soybeans" o que
/// "leche" no coincida con "milk". Ante la duda, agrupa de forma conservadora (por ejemplo,
/// "lactosa" con "leche"), de modo que la regla puede avisar de más pero no de menos.
/// </summary>
public static class EquivalenciasAlergenos
{
    private static readonly IReadOnlyDictionary<string, string[]> Grupos = new Dictionary<string, string[]>
    {
        ["gluten"] = new[]
        {
            "gluten", "trigo", "cebada", "centeno", "avena", "espelta", "kamut", "cereales con gluten",
            "malta", "wheat", "barley", "rye", "oats", "spelt", "malt"
        },
        ["crustaceos"] = new[]
        {
            "crustaceos", "crustaceo", "camaron", "camarones", "langostino", "langostinos", "cangrejo",
            "langosta", "crustaceans", "shrimp", "prawn", "prawns", "crab", "lobster"
        },
        ["huevo"] = new[] { "huevo", "huevos", "egg", "eggs" },
        ["pescado"] = new[] { "pescado", "pescados", "fish" },
        ["mani"] = new[]
        {
            "mani", "cacahuete", "cacahuetes", "cacahuate", "cacahuates", "peanut", "peanuts"
        },
        ["soja"] = new[] { "soja", "soya", "soy", "soybean", "soybeans" },
        ["leche"] = new[]
        {
            "leche", "lactosa", "lacteo", "lacteos", "caseina", "milk", "lactose", "dairy", "casein", "whey"
        },
        ["frutos_secos"] = new[]
        {
            "frutos secos", "fruto seco", "nueces", "nuez", "almendra", "almendras", "avellana", "avellanas",
            "pistacho", "pistachos", "anacardo", "anacardos", "pecana", "pecanas", "macadamia",
            "nuts", "tree nuts", "almonds", "hazelnuts", "walnuts", "cashews", "pistachios", "pecans"
        },
        ["apio"] = new[] { "apio", "celery" },
        ["mostaza"] = new[] { "mostaza", "mustard" },
        ["sesamo"] = new[] { "sesamo", "ajonjoli", "sesame", "sesame seeds" },
        ["sulfitos"] = new[]
        {
            "sulfitos", "anhidrido sulfuroso", "dioxido de azufre", "sulphites", "sulfites",
            "sulphur dioxide and sulphites", "sulfur dioxide and sulfites"
        },
        ["altramuces"] = new[] { "altramuces", "altramuz", "lupino", "lupin" },
        ["moluscos"] = new[]
        {
            "moluscos", "molusco", "calamar", "calamares", "mejillon", "mejillones", "almejas", "ostras",
            "pulpo", "molluscs", "mussels", "squid", "clams", "oysters", "octopus"
        }
    };

    private static readonly IReadOnlyList<(string Clave, string[] Sinonimos)> GruposNormalizados = Grupos
        .Select(g => (
            Clave: g.Key,
            Sinonimos: g.Value
                .Select(s => NormalizadorTerminos.Normalizar(s))
                .Where(s => s.Length > 0)
                .Distinct()
                .ToArray()))
        .ToList();

    private static readonly IReadOnlyDictionary<string, string> ClavePorSinonimo = ConstruirIndice();

    private static Dictionary<string, string> ConstruirIndice()
    {
        var indice = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var (clave, sinonimos) in GruposNormalizados)
        {
            foreach (var sinonimo in sinonimos)
            {
                indice.TryAdd(sinonimo, clave);
            }
        }

        return indice;
    }

    /// <summary>
    /// Devuelve la clave del grupo si el término completo (normalizado) es un sinónimo conocido,
    /// o null si no lo es. "milk" devuelve "leche"; "salsa" devuelve null.
    /// </summary>
    public static string? ClaveCanonica(string? termino)
    {
        var normalizado = NormalizadorTerminos.Normalizar(termino);

        if (normalizado.Length > 0 && ClavePorSinonimo.TryGetValue(normalizado, out var clave))
        {
            return clave;
        }

        return null;
    }

    /// <summary>
    /// Devuelve las claves de todos los grupos cuyo sinónimo aparece dentro del término como
    /// palabra o frase completa. "lecitina de soja" devuelve "soja".
    /// </summary>
    public static IReadOnlyCollection<string> ClavesContenidas(string? termino)
    {
        if (NormalizadorTerminos.Tokenizar(termino).Count == 0)
        {
            return Array.Empty<string>();
        }

        var claves = new List<string>();

        foreach (var (clave, sinonimos) in GruposNormalizados)
        {
            if (sinonimos.Any(s => NormalizadorTerminos.ContieneComoPalabras(termino, s)))
            {
                claves.Add(clave);
            }
        }

        return claves;
    }

    /// <summary>
    /// True si el término vigilado y el término del producto pertenecen al mismo grupo de
    /// equivalencias (por ejemplo "milk" y "leche descremada en polvo").
    /// </summary>
    public static bool Equivalentes(string? terminoVigilado, string? terminoProducto)
    {
        var clavesVigilado = ClavesContenidas(terminoVigilado);

        if (clavesVigilado.Count == 0)
        {
            return false;
        }

        var clavesProducto = ClavesContenidas(terminoProducto);
        return clavesVigilado.Any(clave => clavesProducto.Contains(clave));
    }
}
