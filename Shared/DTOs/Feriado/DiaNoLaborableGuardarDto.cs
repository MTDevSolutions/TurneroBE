using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Feriado;

public class DiaNoLaborableGuardarDto
{
    [Required]
    public DateOnly Fecha { get; set; }

    /// <summary>Ej. "Vacaciones", "Congreso". Se muestra en la agenda.</summary>
    [Required, MaxLength(100)]
    public string Motivo { get; set; } = null!;
}
