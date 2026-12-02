using System.ComponentModel.DataAnnotations;

namespace SmartPantry.Advertencias;

public class DescartarAlertaCompatibilidadInput
{
    [Required]
    [StringLength(256)]
    public string AlertaKey { get; set; } = string.Empty;
}