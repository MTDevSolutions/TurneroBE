namespace Shared.DTOs.Turno;

public class TurnoDto
{
    public int Id { get; set; }
    public int PacienteId { get; set; }
    public string PacienteNombre { get; set; } = null!;
    public string PacienteCelular { get; set; } = null!;
    public int SucursalId { get; set; }
    public string SucursalNombre { get; set; } = null!;

    /// <summary>En UTC (el front lo muestra en la hora local).</summary>
    public DateTimeOffset Inicio { get; set; }
    public DateTimeOffset Fin { get; set; }

    public string Estado { get; set; } = null!;
    public string? CanceladoPor { get; set; }
    public string? MotivoCancelacion { get; set; }
    public string? Notas { get; set; }

    /// <summary>Notas de consulta vigentes (no anuladas) del turno. Solo el número: el texto
    /// se pide aparte y lo ve solo el profesional. Null para la secretaria (TUR-3): ni siquiera sabe si hay.</summary>
    public int? CantidadNotas { get; set; }

    /// <summary>Turno fijo al que pertenece; null si es suelto.</summary>
    public int? SerieTurnoId { get; set; }

    /// <summary>Frecuencia del turno fijo (1 = semanal, 2 = cada 2 semanas); null si es suelto.</summary>
    public int? SerieIntervaloSemanas { get; set; }
}
