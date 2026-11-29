namespace SmartPantry.Advertencias;

/// <summary>
/// Una coincidencia entre algo que el usuario vigila y un dato del producto.
/// </summary>
public class CoincidenciaAlimentariaDto
{
    /// <summary>Si el usuario lo vigila como alérgeno o como ingrediente.</summary>
    public TipoDatoAlimentario TipoVigilado { get; set; }

    /// <summary>Término vigilado, tal como lo escribió el usuario.</summary>
    public string TerminoVigilado { get; set; } = default!;

    /// <summary>Si el dato del producto salió de sus ingredientes o de sus alérgenos.</summary>
    public TipoDatoAlimentario OrigenProducto { get; set; }

    /// <summary>Dato del producto, tal como figura en sus datos.</summary>
    public string TerminoProducto { get; set; } = default!;
}
