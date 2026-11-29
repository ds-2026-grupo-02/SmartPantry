using System.Collections.Generic;

namespace SmartPantry.Advertencias;

/// <summary>
/// Un concepto de la tabla de equivalencias: la categoría de un grupo (por ejemplo "frutos secos")
/// o un ítem específico dentro del grupo (por ejemplo "almendra").
/// </summary>
/// <param name="Grupo">Clave del grupo (por ejemplo "frutos_secos").</param>
/// <param name="Clave">Clave del concepto. Para la categoría coincide con el grupo.</param>
/// <param name="EsCategoria">True si es la categoría general del grupo.</param>
public sealed record ConceptoAlimentario(string Grupo, string Clave, bool EsCategoria);

/// <summary>
/// Un término ya normalizado, tokenizado y con sus conceptos detectados. Se calcula una sola vez
/// por término para no repetir el trabajo al cruzar las listas.
/// </summary>
public sealed class TerminoAnalizado
{
    public TerminoAnalizado(
        string original,
        string normalizado,
        IReadOnlyList<string> tokens,
        IReadOnlyList<ConceptoAlimentario> conceptos,
        ConceptoAlimentario? conceptoExacto)
    {
        Original = original;
        Normalizado = normalizado;
        Tokens = tokens;
        Conceptos = conceptos;
        ConceptoExacto = conceptoExacto;
    }

    /// <summary>Texto original, recortado.</summary>
    public string Original { get; }

    /// <summary>Texto sin acentos, en minúsculas y con espacios simples.</summary>
    public string Normalizado { get; }

    public IReadOnlyList<string> Tokens { get; }

    /// <summary>Conceptos que el término contiene como palabra o frase completa.</summary>
    public IReadOnlyList<ConceptoAlimentario> Conceptos { get; }

    /// <summary>El concepto, solo si el término completo es exactamente un sinónimo conocido.</summary>
    public ConceptoAlimentario? ConceptoExacto { get; }
}
