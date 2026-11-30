using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Plataforma;

/// <summary>
/// Edición de una cuenta desde la consola (reemplaza todos los campos). Sin vencimiento, el worker no
/// la suspende nunca. Con vencimiento y sin fin de gracia, la gracia se calcula sola.
/// </summary>
public class TenantEditarDto
{
    [Required, MaxLength(150)]
    public string Nombre { get; set; } = null!;

    /// <summary>fonoaudiologia | psicologia | medicina_general | otra</summary>
    [Required, MaxLength(30)]
    public string Especialidad { get; set; } = null!;

    /// <summary>Clave de CtePlanes; null = sin plan.</summary>
    [MaxLength(50)]
    public string? Plan { get; set; }

    public DateTime? FechaProximoPago { get; set; }
    public DateTime? FechaFinGracia { get; set; }
}
