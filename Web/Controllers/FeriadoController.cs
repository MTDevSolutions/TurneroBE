using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.DTOs.Feriado;
using Shared.Responses;
using Swashbuckle.AspNetCore.Annotations;

namespace Web.Controllers;

[ApiController]
[Route("api/feriados")]
[Authorize(Policy = "Tenant")]
[Tags("Feriados")]
public class FeriadoController(IFeriadoService feriadoService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Días sin atención de un rango",
        Description = "Feriados nacionales más los días propios de la cuenta entre desde y hasta (fechas yyyy-mm-dd, inclusive, máximo 400 días).")]
    public async Task<ActionResult<BaseResponse<List<FeriadoDto>>>> Listar(
        [FromQuery] DateOnly desde, [FromQuery] DateOnly hasta, CancellationToken cancellationToken)
        => Ok(BaseResponse<List<FeriadoDto>>.Ok(await feriadoService.ListarAsync(desde, hasta, cancellationToken)));

    [HttpPost("propios")]
    [SwaggerOperation(Summary = "Marcar un día propio sin atención", Description = "Solo admin. 409 si ese día ya está marcado.")]
    public async Task<ActionResult<BaseResponse<FeriadoDto>>> AgregarPropio([FromBody] DiaNoLaborableGuardarDto dto, CancellationToken cancellationToken)
        => Ok(BaseResponse<FeriadoDto>.Ok(await feriadoService.AgregarPropioAsync(dto, cancellationToken), "Día marcado.", true));

    [HttpDelete("propios/{id:int}")]
    [SwaggerOperation(Summary = "Quitar un día propio sin atención", Description = "Solo admin.")]
    public async Task<ActionResult<BaseResponse<object>>> QuitarPropio(int id, CancellationToken cancellationToken)
    {
        await feriadoService.QuitarPropioAsync(id, cancellationToken);
        return Ok(BaseResponse<object>.Ok(null!, "Día desmarcado.", true));
    }
}
