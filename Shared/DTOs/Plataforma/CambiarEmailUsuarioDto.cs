using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Plataforma;

/// <summary>Nuevo email (de login) de un usuario del tenant.</summary>
public class CambiarEmailUsuarioDto
{
    [Required, EmailAddress, MaxLength(255)]
    public string Email { get; set; } = null!;
}
