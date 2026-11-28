using System.Collections.Generic;

namespace SmartPantry.Advertencias;

/// <summary>
/// Resultado de contrastar un producto con las preferencias alimentarias del usuario autenticado (RF-12).
/// El estado nunca afirma que el producto sea seguro: SinCoincidenciasDetectadas solo informa que
/// no se encontraron coincidencias con los datos disponibles.
/// </summary>
public class AdvertenciaAlimentariaDto
{
    public EstadoAdvertenciaAlimentaria Estado { get; set; }

    /// <summary>Preferencia del usuario de mostrar alertas en pantalla (true si nunca la configuró).</summary>
    public bool MostrarAlertas { get; set; } = true;

    /// <summary>True si al producto le falta la lista de ingredientes y/o la de alérgenos.</summary>
    public bool DatosIncompletos { get; set; }

    /// <summary>False si el usuario no tiene ningún término vigilado configurado.</summary>
    public bool PreferenciasConfiguradas { get; set; }

    /// <summary>Detalle de las coincidencias. Va vacío si el usuario desactivó mostrar alertas.</summary>
    public List<CoincidenciaAlimentariaDto> Coincidencias { get; set; } = new();
}
