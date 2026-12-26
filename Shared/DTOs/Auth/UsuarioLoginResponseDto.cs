namespace Shared.DTOs.Auth;

/// <summary>
/// Respuesta del login y de elegir/cambiar de cuenta. Con <see cref="RequiereElegirCuenta"/> en true
/// (la persona trabaja en varias cuentas) el token es de "elegir cuenta": solo sirve para
/// <c>POST /api/auth/cuenta</c> y los demás datos de la cuenta (Rol, TenantId, términos) no aplican.
/// </summary>
public class UsuarioLoginResponseDto
{
    public string Token { get; set; } = null!;
    public string Nombre { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Rol { get; set; } = null!;
    public int TenantId { get; set; }
    public DateTimeOffset ExpiraEn { get; set; }

    /// <summary>True si la cuenta no aceptó los términos vigentes: el front muestra la pantalla
    /// de aceptación antes que nada (el resto de la API responde 403 TERMINOS_PENDIENTES).</summary>
    public bool TerminosPendientes { get; set; }

    /// <summary>Paleta del color principal de la cuenta, para pintar la app desde el login.</summary>
    public string ColorPrincipal { get; set; } = null!;

    /// <summary>La persona trabaja en varias cuentas y tiene que elegir una (TUR-2).</summary>
    public bool RequiereElegirCuenta { get; set; }

    /// <summary>Las cuentas para elegir, cuando <see cref="RequiereElegirCuenta"/>. Null si no.</summary>
    public List<CuentaDto>? Cuentas { get; set; }

    /// <summary>Invitaciones pendientes (TUR-3). Si hay, el login pasa por el selector aunque haya una sola cuenta.</summary>
    public List<InvitacionDto>? Invitaciones { get; set; }

    /// <summary>En cuántas cuentas puede trabajar: con más de una, el front muestra el selector.</summary>
    public int CantidadCuentas { get; set; }

    /// <summary>Hay que pedirle una clave nueva antes de seguir (ej. después de una clave temporal).</summary>
    public bool DebeCambiarClave { get; set; }
}
