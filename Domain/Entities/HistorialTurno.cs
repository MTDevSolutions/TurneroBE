using Domain.Entities.Abstractions;

namespace Domain.Entities;

/// <summary>
/// Un cambio en un turno: quién lo hizo (una persona de la cuenta, el paciente por WhatsApp o el sistema)
/// y qué cambió. Entidad de dominio: se filtra por tenant. Solo se agregan filas; los turnos anteriores a
/// esta tabla no tienen historial.
/// </summary>
public class HistorialTurno : ITenantEntity
{
    public long Id { get; set; }
    public int TenantId { get; set; }
    public int TurnoId { get; set; }

    /// <summary>Quién de la cuenta lo hizo. Null si fue el paciente o el sistema.</summary>
    public int? UsuarioId { get; set; }

    /// <summary>usuario | paciente | sistema (ver CteHistorialTurno).</summary>
    public string Origen { get; set; } = null!;

    /// <summary>creado | movido | estado | editado | cancelado (ver CteHistorialTurno).</summary>
    public string Accion { get; set; } = null!;

    /// <summary>Qué cambió, en texto para mostrar (ej. "del jueves 4/12 15:00 al viernes 5/12 16:00").</summary>
    public string? Detalle { get; set; }

    /// <summary>UTC.</summary>
    public DateTime Fecha { get; set; }

    public Turno Turno { get; set; } = null!;
    public Usuario? Usuario { get; set; }
}
