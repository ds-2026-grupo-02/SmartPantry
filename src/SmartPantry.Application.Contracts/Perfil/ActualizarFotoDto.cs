using System.ComponentModel.DataAnnotations;

namespace SmartPantry.Perfil;

public class ActualizarFotoDto
{
    [Required]
    [MaxLength(3_000_000)]
    public string FotoBase64 { get; set; } = string.Empty;
}
