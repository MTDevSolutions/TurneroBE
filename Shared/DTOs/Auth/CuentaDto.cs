using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Auth;

/// <summary>Una cuenta en la que trabaja la persona, para el selector de agenda (TUR-2).</summary>
public class CuentaDto
{
    public int TenantId { get; set; }
    public string Nombre { get; set; } = null!;

    /// <summary>fonoaudiologia | psicologia | medicina_general | otra</summary>
    public string Especialidad { get; set; } = null!;

    /// <summary>Rol de la persona en esa cuenta (admin | secretaria).</summary>
    public string Rol { get; set; } = null!;

    /// <summary>Suspendida (ej. por falta de pago): se muestra pero no se puede elegir.</summary>
    public bool Suspendida { get; set; }

    public string ColorPrincipal { get; set; } = null!;

    /// <summary>Es la cuenta con la que está trabajando ahora (solo en <c>GET /api/auth/cuentas</c>).</summary>
    public bool Actual { get; set; }
}

public class ElegirCuentaDto
{
    [Range(1, int.MaxValue)]
    public int TenantId { get; set; }
}

public class CambiarClaveDto
{
    [Required]
    public string Actual { get; set; } = null!;

    [Required, MinLength(8)]
    public string Nueva { get; set; } = null!;
}

/// <summary>Una invitación a trabajar en otra cuenta (TUR-3): la persona la acepta o la rechaza.</summary>
public class InvitacionDto
{
    /// <summary>Id del Usuario pendiente: va en la URL de aceptar y rechazar.</summary>
    public int UsuarioId { get; set; }
    public int TenantId { get; set; }

    /// <summary>Nombre de la cuenta que la invitó.</summary>
    public string Nombre { get; set; } = null!;
    public string Especialidad { get; set; } = null!;
    public string ColorPrincipal { get; set; } = null!;
}
