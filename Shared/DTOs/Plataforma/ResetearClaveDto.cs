using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Plataforma;

public class ResetearClaveDto
{
    [Required, MinLength(8)]
    public string NuevaPassword { get; set; } = null!;
}
