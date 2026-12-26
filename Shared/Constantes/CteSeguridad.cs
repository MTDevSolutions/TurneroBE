namespace Shared.Constantes;

/// <summary>
/// Nombres de claims y valores usados en el JWT para el modelo de acceso multi-tenant.
/// </summary>
public static class CteSeguridad
{
    // --- Claims ---
    public const string ClaimTenantId = "tenant_id";
    public const string ClaimRol = "rol";
    public const string ClaimTipoAcceso = "tipo_acceso";
    /// <summary>La persona que entró (Acceso). Lo llevan el token de cuenta y el de elegir cuenta.</summary>
    public const string ClaimAccesoId = "acceso_id";

    // --- Valores de tipo_acceso ---
    public const string TipoAccesoPlataforma = "plataforma"; // superadmin (sin tenant_id)
    public const string TipoAccesoTenant = "tenant";         // usuario de negocio
    /// <summary>Token corto para elegir con qué cuenta trabajar (TUR-2). No abre nada más que el selector.</summary>
    public const string TipoAccesoSeleccion = "seleccion";

    // --- Policies ---
    public const string PolicySuperadmin = "Superadmin";
    public const string PolicyTenant = "Tenant";
    /// <summary>Token de cuenta o de elegir cuenta: listar y elegir cuentas, cambiar la propia clave, salir.</summary>
    public const string PolicyAcceso = "Acceso";
    /// <summary>Token de cuenta con rol admin: lo que es solo de la profesional (configuración, textos,
    /// términos, notas, equipo, WhatsApp oficial). La secretaria recibe 403 (TUR-3).</summary>
    public const string PolicyAdminCuenta = "AdminCuenta";

    /// <summary>Data del 403 cuando el usuario fue desactivado en la cuenta: el front cierra la sesión.</summary>
    public const string CodigoUsuarioInactivo = "USUARIO_INACTIVO";

    /// <summary>Minutos que dura el token de elegir cuenta.</summary>
    public const int MinutosSeleccion = 10;
}
