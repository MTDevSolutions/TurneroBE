using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.DTOs.Whatsapp;
using Shared.Constantes;
using Shared.Responses;
using Swashbuckle.AspNetCore.Annotations;

namespace Web.Controllers;

/// <summary>WhatsApp por la API oficial de Meta: estado, alta y baja del número de la cuenta.</summary>
[ApiController]
[Route("api/whatsapp/oficial")]
[Authorize(Policy = "Tenant")]
[Tags("WhatsApp")]
public class WhatsappOficialController(IWhatsappOficialService oficialService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Estado del WhatsApp oficial",
        Description = "Si el canal oficial está disponible en este entorno y si la cuenta tiene un número conectado.")]
    public async Task<ActionResult<BaseResponse<WhatsappOficialEstadoDto>>> Estado(CancellationToken cancellationToken)
        => Ok(BaseResponse<WhatsappOficialEstadoDto>.Ok(await oficialService.EstadoAsync(cancellationToken)));

    [Authorize(Policy = CteSeguridad.PolicyAdminCuenta)]
    [HttpPost("conectar")]
    [SwaggerOperation(Summary = "Conectar WhatsApp oficial",
        Description = "Link de un solo uso (1 h) al alta de Meta. 403 si no es el titular; 409 si ya hay un número o el canal no está disponible.")]
    public async Task<ActionResult<BaseResponse<WhatsappOficialLinkDto>>> Conectar(CancellationToken cancellationToken)
        => Ok(BaseResponse<WhatsappOficialLinkDto>.Ok(await oficialService.ConectarAsync(cancellationToken)));

    [Authorize(Policy = CteSeguridad.PolicyAdminCuenta)]
    [HttpDelete]
    [SwaggerOperation(Summary = "Desconectar WhatsApp oficial",
        Description = "La cuenta deja de usar la API oficial. 403 si no es el titular.")]
    public async Task<ActionResult<BaseResponse<object>>> Desconectar(CancellationToken cancellationToken)
    {
        await oficialService.DesconectarAsync(cancellationToken);
        return Ok(BaseResponse<object>.Ok(null!, "WhatsApp oficial desconectado.", true));
    }
}
