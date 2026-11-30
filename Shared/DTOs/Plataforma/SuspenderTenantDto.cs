using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Plataforma;

public class SuspenderTenantDto
{
    /// <summary>Por qué se suspende (queda guardado y se ve en la consola). Opcional.</summary>
    [MaxLength(250)]
    public string? Motivo { get; set; }
}
