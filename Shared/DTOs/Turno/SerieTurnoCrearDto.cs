using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Turno;

/// <summary>
/// Alta de un turno fijo. Los datos del primer turno son los mismos que los de un turno suelto; se
/// suman la frecuencia y, opcionalmente, hasta cuándo (una fecha o una cantidad de sesiones, no las dos).
/// </summary>
public class SerieTurnoCrearDto : TurnoGuardarDto
{
    /// <summary>1 = todas las semanas, 2 = cada 2 semanas.</summary>
    [Range(1, 2)]
    public int IntervaloSemanas { get; set; } = 1;

    /// <summary>Último día (hora de Argentina) con turno, inclusive. Null = sin fin.</summary>
    public DateOnly? HastaFecha { get; set; }

    /// <summary>Cantidad total de turnos, contando el primero. Null = sin fin.</summary>
    [Range(2, 52)]
    public int? CantidadSesiones { get; set; }

    /// <summary>True = las fechas que caen en feriado (o en un día propio sin atención) no se agendan.</summary>
    public bool SaltearFeriados { get; set; }
}
