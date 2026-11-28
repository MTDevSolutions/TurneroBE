using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Turno;

public class SerieTurnoTerminarDto
{
    /// <summary>Opcional: queda como motivo de cancelación de los turnos que se cancelan.</summary>
    [MaxLength(250)]
    public string? Motivo { get; set; }
}
