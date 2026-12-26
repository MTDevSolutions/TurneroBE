namespace Domain.Entities;

/// <summary>
/// La persona que entra (TUR-2): email y clave, válidos para todas sus cuentas. Entidad de plataforma
/// (sin filtro de tenant): el login la busca antes de saber con qué cuenta va a trabajar. Lo de cada
/// cuenta (rol, celular, activo en esa cuenta) vive en <see cref="Usuario"/>.
/// </summary>
public class Acceso
{
    public int Id { get; set; }

    /// <summary>Único global, en minúsculas.</summary>
    public string Email { get; set; } = null!;

    public string PasswordHash { get; set; } = null!;

    /// <summary>Nombre de la persona: es el mismo en todas sus cuentas.</summary>
    public string Nombre { get; set; } = null!;

    /// <summary>Se le pide una clave nueva al entrar (ej. después de una clave temporal).</summary>
    public bool DebeCambiarClave { get; set; }

    /// <summary>False = no puede entrar a ninguna de sus cuentas.</summary>
    public bool Activo { get; set; } = true;

    public DateTime FechaAlta { get; set; }
}
