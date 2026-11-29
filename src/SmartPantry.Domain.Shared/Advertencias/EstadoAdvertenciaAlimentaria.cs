namespace SmartPantry.Advertencias;

/// <summary>
/// Resultado de contrastar los datos de un producto con las preferencias alimentarias del usuario.
/// </summary>
public enum EstadoAdvertenciaAlimentaria
{
    /// <summary>Se encontró al menos una coincidencia con lo que el usuario vigila.</summary>
    ConAdvertencias = 0,

    /// <summary>
    /// No se encontraron coincidencias con los datos disponibles del producto.
    /// NUNCA significa "libre de riesgo": solo informa que la comparación no detectó nada.
    /// </summary>
    SinCoincidenciasDetectadas = 1,

    /// <summary>
    /// Faltan datos del producto (ingredientes y/o alérgenos) y no hay coincidencias,
    /// por lo que no se puede afirmar nada.
    /// </summary>
    NoVerificable = 2
}
