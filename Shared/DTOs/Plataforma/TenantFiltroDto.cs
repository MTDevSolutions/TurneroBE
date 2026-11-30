namespace Shared.DTOs.Plataforma;

/// <summary>Filtros de la lista de cuentas. Todos opcionales.</summary>
public class TenantFiltroDto
{
    /// <summary>activo | suspendido | cancelado</summary>
    public string? Estado { get; set; }

    /// <summary>Ver CteSituacionPago.</summary>
    public string? SituacionPago { get; set; }

    /// <summary>Texto en el nombre de la cuenta (sin distinguir mayúsculas).</summary>
    public string? Buscar { get; set; }
}
