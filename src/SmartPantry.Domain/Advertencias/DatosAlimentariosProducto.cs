namespace SmartPantry.Advertencias;

/// <summary>
/// Datos alimentarios de un producto tal como se almacenan: ingredientes como texto libre
/// y alérgenos como lista separada por comas. Cualquiera de los dos puede ser nulo.
/// </summary>
public record DatosAlimentariosProducto(string? Ingredientes, string? Alergenos);
