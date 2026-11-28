using Domain.Entities.Abstractions;

namespace Domain.Entities;

/// <summary>
/// Turno fijo: el mismo paciente, el mismo día y la misma hora cada 1 o 2 semanas. No reemplaza a
/// <see cref="Turno"/>: cada repetición es un turno común (con su recordatorio y su Sí/No) que apunta
/// acá con <see cref="Turno.SerieTurnoId"/> y su número de repetición (<see cref="Turno.SerieIndice"/>).
/// Las repeticiones se generan por adelantado: todas juntas si la serie tiene fin, o una ventana de
/// semanas si no lo tiene (un worker la va corriendo).
/// </summary>
public class SerieTurno : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int PacienteId { get; set; }
    public int SucursalId { get; set; }

    /// <summary>
    /// Inicio (UTC) de la repetición 0. La repetición k cae k × IntervaloSemanas semanas después, a la
    /// misma hora de Argentina. Al cambiar el horario "desde este turno" se recalcula para que la
    /// repetición elegida caiga en el horario nuevo, así que puede no coincidir con el primer turno real.
    /// </summary>
    public DateTime InicioBase { get; set; }

    public int DuracionMinutos { get; set; }

    /// <summary>1 = todas las semanas, 2 = cada 2 semanas.</summary>
    public int IntervaloSemanas { get; set; } = 1;

    /// <summary>Último día (hora de Argentina) en que puede caer una repetición. Null = sin fecha de fin.</summary>
    public DateOnly? HastaFecha { get; set; }

    /// <summary>Cantidad total de repeticiones (incluidas las salteadas por superposición). Null = sin tope.</summary>
    public int? CantidadSesiones { get; set; }

    /// <summary>Próxima repetición por generar.</summary>
    public int ProximoIndice { get; set; }

    /// <summary>Inicio (UTC) de la próxima repetición por generar. Null si ya no quedan.</summary>
    public DateTime? ProximoInicio { get; set; }

    /// <summary>False cuando se generaron todas las repeticiones o la profesional la terminó.</summary>
    public bool Activa { get; set; } = true;

    /// <summary>Si es true, las fechas que caen en feriado o en un día propio sin atención no se agendan.</summary>
    public bool SaltearFeriados { get; set; }

    public string? Notas { get; set; }

    public DateTime FechaAlta { get; set; }

    /// <summary>Cuándo la profesional la dio de baja. Null si terminó sola o sigue activa.</summary>
    public DateTime? FechaBaja { get; set; }

    public Paciente Paciente { get; set; } = null!;
    public Sucursal Sucursal { get; set; } = null!;
}
