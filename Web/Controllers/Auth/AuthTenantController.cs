using Application.Exceptions;
using Application.Helpers;
using Application.Interfaces;
using Application.UseCases.Auth;
using Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.Constantes;
using Shared.DTOs.Auth;
using Shared.Responses;
using Swashbuckle.AspNetCore.Annotations;
using Web.Helpers;

namespace Web.Controllers.Auth;

/// <summary>
/// Login de las personas que trabajan en una o varias cuentas (TUR-2). Con una sola cuenta se entra
/// directo, igual que antes. Con varias, el login devuelve las cuentas y un token corto de "elegir cuenta"
/// que solo sirve para los endpoints de esta clase marcados con la policy <c>Acceso</c>.
/// </summary>
[ApiController]
[Route("api/auth")]
[Tags("Auth Tenant")]
public class AuthTenantController(
    AutenticacionUsuario autenticacion,
    JwtTokenGenerator jwtTokenGenerator,
    ITenantEstadoService tenantEstadoService,
    IConfiguration configuration) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    [SwaggerOperation(Summary = "Login de usuario de la cuenta",
        Description = "Valida credenciales (email único global). Con una sola cuenta emite el JWT de la cuenta (tenant_id y rol). " +
                      "Con varias, o con invitaciones pendientes (TUR-3), responde requiereElegirCuenta, la lista de cuentas " +
                      "(las suspendidas se ven pero no se eligen), las invitaciones " +
                      "y un token de elegir cuenta de 10 minutos, que solo sirve para POST /api/auth/cuenta.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<BaseResponse<UsuarioLoginResponseDto>>> Login([FromBody] UsuarioLoginDto dto, CancellationToken cancellationToken)
    {
        var resultado = await autenticacion.LoginAsync(dto.Email, dto.Password, cancellationToken);
        if (resultado.Unica is { } unica)
            return Ok(await EntrarAsync(resultado.Acceso, unica, resultado.Cuentas.Count, cancellationToken));

        var acceso = resultado.Acceso;
        var expira = DateTimeOffset.UtcNow.AddMinutes(CteSeguridad.MinutosSeleccion);
        var token = jwtTokenGenerator.GenerarTokenSeleccion(acceso.Id, acceso.Email, acceso.Nombre);
        AuthCookies.Escribir(HttpContext, configuration, token, expira);

        var response = new UsuarioLoginResponseDto
        {
            Token = token,
            Nombre = acceso.Nombre,
            Email = acceso.Email,
            Rol = string.Empty,
            ExpiraEn = expira,
            ColorPrincipal = resultado.Cuentas.FirstOrDefault()?.ColorPrincipal ?? CteColores.Rosa,
            RequiereElegirCuenta = true,
            Cuentas = resultado.Cuentas.Select(c => Mapear(c, actualTenantId: null)).ToList(),
            Invitaciones = resultado.Invitaciones.Select(MapearInvitacion).ToList(),
            CantidadCuentas = resultado.Cuentas.Count,
            DebeCambiarClave = acceso.DebeCambiarClave
        };
        var mensaje = resultado.Invitaciones.Count > 0
            ? $"Hola {acceso.Nombre}: te sumaron a una agenda."
            : $"Hola {acceso.Nombre}: elegí con qué agenda trabajás.";
        return Ok(BaseResponse<UsuarioLoginResponseDto>.Ok(response, mensaje, false));
    }

    [Authorize(Policy = CteSeguridad.PolicyAcceso)]
    [HttpGet("cuentas")]
    [SwaggerOperation(Summary = "Mis cuentas", Description = "Las cuentas en las que trabaja la persona, para el selector de agenda. Marca la actual.")]
    public async Task<ActionResult<BaseResponse<List<CuentaDto>>>> Cuentas(CancellationToken cancellationToken)
    {
        var cuentas = await autenticacion.CuentasAsync(AccesoId(), cancellationToken);
        var actual = int.TryParse(User.FindFirst(CteSeguridad.ClaimTenantId)?.Value, out var t) ? t : (int?)null;
        return Ok(BaseResponse<List<CuentaDto>>.Ok(cuentas.Select(c => Mapear(c, actual)).ToList()));
    }

    [Authorize(Policy = CteSeguridad.PolicyAcceso)]
    [HttpPost("cuenta")]
    [SwaggerOperation(Summary = "Elegir o cambiar de cuenta",
        Description = "Emite el JWT de esa cuenta sin volver a pedir la clave. Solo cuentas donde la persona está activa y aceptada; " +
                      "403 si no es suya o está suspendida.")]
    public async Task<ActionResult<BaseResponse<UsuarioLoginResponseDto>>> ElegirCuenta([FromBody] ElegirCuentaDto dto, CancellationToken cancellationToken)
    {
        var accesoId = AccesoId();
        var (acceso, cuenta) = await autenticacion.ElegirCuentaAsync(accesoId, dto.TenantId, cancellationToken);
        var cantidad = (await autenticacion.CuentasAsync(accesoId, cancellationToken)).Count;
        return Ok(await EntrarAsync(acceso, cuenta, cantidad, cancellationToken));
    }

    [Authorize(Policy = CteSeguridad.PolicyAcceso)]
    [HttpGet("invitaciones")]
    [SwaggerOperation(Summary = "Mis invitaciones", Description = "Cuentas que sumaron a la persona y todavía no aceptó (TUR-3).")]
    public async Task<ActionResult<BaseResponse<List<InvitacionDto>>>> Invitaciones(CancellationToken cancellationToken)
    {
        var invitaciones = await autenticacion.InvitacionesAsync(AccesoId(), cancellationToken);
        return Ok(BaseResponse<List<InvitacionDto>>.Ok(invitaciones.Select(MapearInvitacion).ToList()));
    }

    [Authorize(Policy = CteSeguridad.PolicyAcceso)]
    [HttpPost("invitaciones/{usuarioId:int}/aceptar")]
    [SwaggerOperation(Summary = "Aceptar invitación", Description = "Desde ahí la cuenta aparece en el selector. 404 si no es una invitación pendiente propia.")]
    public async Task<ActionResult<BaseResponse<string>>> AceptarInvitacion(int usuarioId, CancellationToken cancellationToken)
    {
        await autenticacion.AceptarInvitacionAsync(AccesoId(), usuarioId, cancellationToken);
        return Ok(BaseResponse<string>.Ok(null, "Invitación aceptada.", true));
    }

    [Authorize(Policy = CteSeguridad.PolicyAcceso)]
    [HttpPost("invitaciones/{usuarioId:int}/rechazar")]
    [SwaggerOperation(Summary = "Rechazar invitación", Description = "La borra. La cuenta puede volver a invitarla.")]
    public async Task<ActionResult<BaseResponse<string>>> RechazarInvitacion(int usuarioId, CancellationToken cancellationToken)
    {
        await autenticacion.RechazarInvitacionAsync(AccesoId(), usuarioId, cancellationToken);
        return Ok(BaseResponse<string>.Ok(null, "Invitación rechazada.", true));
    }

    [Authorize(Policy = CteSeguridad.PolicyAcceso)]
    [HttpPut("clave")]
    [SwaggerOperation(Summary = "Cambiar mi clave", Description = "Pide la clave actual. Vale para todas las cuentas de la persona.")]
    public async Task<ActionResult<BaseResponse<string>>> CambiarClave([FromBody] CambiarClaveDto dto, CancellationToken cancellationToken)
    {
        await autenticacion.CambiarClaveAsync(AccesoId(), dto.Actual, dto.Nueva, cancellationToken);
        return Ok(BaseResponse<string>.Ok(null, "Clave actualizada.", true));
    }

    [Authorize(Policy = CteSeguridad.PolicyAcceso)]
    [HttpPost("logout")]
    [SwaggerOperation(Summary = "Logout", Description = "Expira las cookies access_token y csrf_token.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public ActionResult<BaseResponse<string>> Logout()
    {
        AuthCookies.Borrar(HttpContext, configuration);
        return Ok(BaseResponse<string>.Ok(null, "Sesión cerrada", true));
    }

    private async Task<BaseResponse<UsuarioLoginResponseDto>> EntrarAsync(Acceso acceso, CuentaDeAcceso cuenta, int cantidadCuentas, CancellationToken cancellationToken)
    {
        var expira = DateTimeOffset.UtcNow.AddMinutes(jwtTokenGenerator.MinutosCuenta);
        var token = jwtTokenGenerator.GenerarTokenCuenta(cuenta.UsuarioId, acceso.Id, acceso.Email, acceso.Nombre, cuenta.TenantId, cuenta.Rol);
        AuthCookies.Escribir(HttpContext, configuration, token, expira);

        var versionAceptada = await tenantEstadoService.ObtenerVersionTerminosAsync(cuenta.TenantId, cancellationToken);
        var response = new UsuarioLoginResponseDto
        {
            Token = token,
            Nombre = acceso.Nombre,
            Email = acceso.Email,
            Rol = cuenta.Rol,
            TenantId = cuenta.TenantId,
            ExpiraEn = expira,
            TerminosPendientes = versionAceptada != CteTerminos.VersionVigente,
            ColorPrincipal = cuenta.ColorPrincipal ?? CteColores.Rosa,
            CantidadCuentas = cantidadCuentas,
            DebeCambiarClave = acceso.DebeCambiarClave
        };
        return BaseResponse<UsuarioLoginResponseDto>.Ok(response, $"Bienvenido {acceso.Nombre}", true);
    }

    private int AccesoId()
        => int.TryParse(User.FindFirst(CteSeguridad.ClaimAccesoId)?.Value, out var id) && id > 0
            ? id
            : throw AppException.CredencialesInvalidas();

    private static CuentaDto Mapear(CuentaDeAcceso c, int? actualTenantId) => new()
    {
        TenantId = c.TenantId,
        Nombre = c.TenantNombre,
        Especialidad = c.Especialidad,
        Rol = c.Rol,
        Suspendida = c.Suspendida,
        ColorPrincipal = c.ColorPrincipal ?? CteColores.Rosa,
        Actual = c.TenantId == actualTenantId
    };

    private static InvitacionDto MapearInvitacion(CuentaDeAcceso c) => new()
    {
        UsuarioId = c.UsuarioId,
        TenantId = c.TenantId,
        Nombre = c.TenantNombre,
        Especialidad = c.Especialidad,
        ColorPrincipal = c.ColorPrincipal ?? CteColores.Rosa
    };
}
