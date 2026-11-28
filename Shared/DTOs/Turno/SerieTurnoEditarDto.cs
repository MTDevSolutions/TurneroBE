using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Turno;

/// <summary>"Este y los siguientes": nuevo horario (y consultorio, duración y notas) desde un turno de la serie.
/// El paciente y la frecuencia no cambian.</summary>
public class SerieTurnoEditarDto
{
    /// <summary>Consultorio. Opcional si la cuenta tiene un solo consultorio activo.</summary>
    public int? SucursalId { get; set; }

    /// <summary>Nuevo inicio del turno elegido, con offset. Los siguientes caen el mismo día de la semana y a la misma hora.</summary>
    [Required]
    public DateTimeOffset Inicio { get; set; }

    /// <summary>Opcional: si no viene, se mantiene la de la serie.</summary>
    [Range(5, 480)]
    public int? DuracionMinutos { get; set; }

    [MaxLength(500)]
    public string? Notas { get; set; }
}
