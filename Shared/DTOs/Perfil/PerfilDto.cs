using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Perfil;

/// <summary>Mi perfil (TUR-5): el nombre es de la persona (todas sus cuentas); celular y avisos, de esta cuenta.</summary>
public class PerfilDto
{
    public string Nombre { get; set; } = null!;
    public string Email { get; set; } = null!;

    /// <summary>admin | secretaria, en esta cuenta.</summary>
    public string Rol { get; set; } = null!;
    public string? Celular { get; set; }
    public bool RecibeAvisos { get; set; }
}

public class PerfilEditarDto
{
    [Required, MaxLength(150)]
    public string Nombre { get; set; } = null!;

    [MaxLength(30)]
    public string? Celular { get; set; }

    public bool RecibeAvisos { get; set; }
}
