
using System;

namespace SmartPantry.Productos;

public class ExternalProductDto
{
    public string? Nombre { get; set; }
    public string? NombreEs { get; set; }
    public string? Cantidad { get; set; }
    public string? Marca { get; set; }
    public string? ImagenUrl { get; set; }
    public string? CodigoBarras { get; set; }
    public string? Categorias { get; set; }
    public string? Ingredientes { get; set; }
    public string? IngredientesEn { get; set; }
    public string? Alergenos { get; set; }
    public string? NutriScore { get; set; }
    public int? Nova { get; set; }

    /// <summary>Contraste del producto con las preferencias del usuario (RF-12). Lo completa el servicio.</summary>
    public SmartPantry.Advertencias.AdvertenciaAlimentariaDto? Advertencia { get; set; }
}
