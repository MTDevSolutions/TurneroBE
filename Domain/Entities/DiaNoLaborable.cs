using Domain.Entities.Abstractions;

namespace Domain.Entities;

/// <summary>Día que la profesional marca como sin atención (vacaciones, congreso, feriado provincial...).</summary>
public class DiaNoLaborable : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public DateOnly Fecha { get; set; }
    public string Motivo { get; set; } = null!;
}
