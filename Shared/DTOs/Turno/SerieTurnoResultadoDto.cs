namespace Shared.DTOs.Turno;

/// <summary>Resultado de crear un turno fijo o cambiarle el horario.</summary>
public class SerieTurnoResultadoDto
{
    public int SerieTurnoId { get; set; }

    /// <summary>Turnos creados o movidos, en orden.</summary>
    public List<TurnoDto> Turnos { get; set; } = [];

    /// <summary>Fechas (UTC) que no se agendaron (o se cancelaron) porque se superponían con otro turno.</summary>
    public List<DateTimeOffset> FechasSuperpuestas { get; set; } = [];

    /// <summary>Fechas (UTC) que caen en feriado o en un día propio sin atención. Si la serie saltea feriados,
    /// no se agendaron; si no, se agendaron igual y se avisan para que la profesional decida.</summary>
    public List<DateTimeOffset> FechasEnFeriado { get; set; } = [];
}
