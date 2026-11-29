namespace SmartPantry.Advertencias;

/// <summary>
/// Una coincidencia entre un término que el usuario vigila y un término del producto.
/// </summary>
/// <param name="TipoVigilado">Si el usuario lo vigila como alérgeno o como ingrediente.</param>
/// <param name="TerminoVigilado">Término vigilado, tal como lo escribió el usuario.</param>
/// <param name="OrigenProducto">Si el término del producto salió de sus ingredientes o de sus alérgenos.</param>
/// <param name="TerminoProducto">Término del producto, tal como figura en sus datos.</param>
public record CoincidenciaAlimentaria(
    TipoDatoAlimentario TipoVigilado,
    string TerminoVigilado,
    TipoDatoAlimentario OrigenProducto,
    string TerminoProducto);
