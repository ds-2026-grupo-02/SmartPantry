using System.ComponentModel.DataAnnotations;

namespace SmartPantry.Advertencias;

public class DescartarAlertaCompatibilidadInput
{
    [Required]
    [StringLength(AlertaCompatibilidadDescartadaConsts.MaxAlertaKeyLength)] 
    public string AlertaKey { get; set; } = string.Empty;
}