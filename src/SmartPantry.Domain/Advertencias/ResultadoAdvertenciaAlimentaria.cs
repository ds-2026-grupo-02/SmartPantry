using System.Collections.Generic;

namespace SmartPantry.Advertencias;

/// <summary>
/// Resultado estructurado de evaluar un producto contra las preferencias de un usuario.
/// </summary>
public class ResultadoAdvertenciaAlimentaria
{
    public ResultadoAdvertenciaAlimentaria(
        EstadoAdvertenciaAlimentaria estado,
        IReadOnlyList<CoincidenciaAlimentaria> coincidencias,
        bool datosIncompletos,
        bool preferenciasConfiguradas)
    {
        Estado = estado;
        Coincidencias = coincidencias;
        DatosIncompletos = datosIncompletos;
        PreferenciasConfiguradas = preferenciasConfiguradas;
    }

    public EstadoAdvertenciaAlimentaria Estado { get; }

    /// <summary>Coincidencias encontradas (vacía salvo que el estado sea ConAdvertencias).</summary>
    public IReadOnlyList<CoincidenciaAlimentaria> Coincidencias { get; }

    /// <summary>True si al producto le falta la lista de ingredientes y/o la de alérgenos.</summary>
    public bool DatosIncompletos { get; }

    /// <summary>False si el usuario no tiene ningún término vigilado configurado.</summary>
    public bool PreferenciasConfiguradas { get; }
}
