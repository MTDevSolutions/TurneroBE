namespace Shared.Constantes;

/// <summary>Roles de los usuarios de una cuenta (claim "rol" del JWT).</summary>
public static class CteRoles
{
    /// <summary>El profesional dueño de la cuenta.</summary>
    public const string Admin = "admin";

    /// <summary>Maneja la agenda, los pacientes y el QR del WhatsApp, no la cuenta (TUR-3). La suma la profesional.</summary>
    public const string Secretaria = "secretaria";
}
