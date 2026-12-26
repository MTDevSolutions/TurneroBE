using Application.Interfaces;
using Application.UseCases.Security_Context;
using Shared.Constantes;
using Shared.Responses;

namespace Web.Middleware;

/// <summary>
/// Corta los requests de alguien que el titular desactivó en la cuenta (TUR-3): 403 USUARIO_INACTIVO y el
/// front cierra la sesión. Sin esto, la persona seguiría operando hasta que venza su token.
/// Solo mira tokens de cuenta; superadmin, anónimos y el token de elegir cuenta pasan.
/// Debe ir DESPUÉS de UseAuthentication y de TenantSuspendidoMiddleware.
/// </summary>
public class UsuarioActivoMiddleware(RequestDelegate next)
{
    public async Task Invoke(
        HttpContext context,
        ITenantContext tenantContext,
        ISecurityContextService currentUser,
        IUsuarioEstadoService usuarioEstado)
    {
        if (tenantContext.TenantId is > 0 && !tenantContext.EsSuperadmin && currentUser.Id > 0
            && !await usuarioEstado.EstaHabilitadoAsync(currentUser.Id, context.RequestAborted))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(BaseResponse<string>.Fail(
                "Tu usuario está desactivado en esta cuenta. Hablá con el titular.", data: CteSeguridad.CodigoUsuarioInactivo, toast: true));
            return;
        }

        await next(context);
    }
}
