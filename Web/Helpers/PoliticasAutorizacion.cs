using Microsoft.AspNetCore.Authorization;
using Shared.Constantes;

namespace Web.Helpers;

/// <summary>
/// Policies de la API según el claim tipo_acceso del JWT. Separadas de Program.cs para poder probarlas.
/// <list type="bullet">
/// <item><c>Superadmin</c>: solo <c>plataforma</c>.</item>
/// <item><c>Tenant</c>: solo <c>tenant</c> (token de una cuenta).</item>
/// <item><c>AdminCuenta</c>: <c>tenant</c> con rol <c>admin</c>. Lo que es solo del titular (TUR-3).</item>
/// <item><c>Acceso</c>: <c>tenant</c> o <c>seleccion</c>, con acceso_id: listar y elegir cuentas, cambiar la clave, salir.</item>
/// <item>Por defecto (un <c>[Authorize]</c> suelto): <c>tenant</c> o <c>plataforma</c>. Así el token de elegir
/// cuenta (TUR-2) nunca entra a un endpoint que no lo nombre explícitamente.</item>
/// </list>
/// </summary>
public static class PoliticasAutorizacion
{
    public static void Configurar(AuthorizationOptions options)
    {
        options.AddPolicy(CteSeguridad.PolicySuperadmin, p => p.RequireClaim(CteSeguridad.ClaimTipoAcceso, CteSeguridad.TipoAccesoPlataforma));
        options.AddPolicy(CteSeguridad.PolicyTenant, p => p.RequireClaim(CteSeguridad.ClaimTipoAcceso, CteSeguridad.TipoAccesoTenant));
        options.AddPolicy(CteSeguridad.PolicyAdminCuenta, p => p
            .RequireClaim(CteSeguridad.ClaimTipoAcceso, CteSeguridad.TipoAccesoTenant)
            .RequireClaim(CteSeguridad.ClaimRol, CteRoles.Admin));
        options.AddPolicy(CteSeguridad.PolicyAcceso, p => p
            .RequireClaim(CteSeguridad.ClaimTipoAcceso, CteSeguridad.TipoAccesoTenant, CteSeguridad.TipoAccesoSeleccion)
            .RequireClaim(CteSeguridad.ClaimAccesoId));

        options.DefaultPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .RequireClaim(CteSeguridad.ClaimTipoAcceso, CteSeguridad.TipoAccesoTenant, CteSeguridad.TipoAccesoPlataforma)
            .Build();
    }
}
