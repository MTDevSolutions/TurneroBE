using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.DTOs.Plataforma;
using Shared.Responses;
using Swashbuckle.AspNetCore.Annotations;

namespace Web.Controllers;

[ApiController]
[Route("api/plataforma")]
[Authorize(Policy = "Superadmin")]
[Tags("Tenants (plataforma)")]
public class PlataformaController(IPlataformaInfoService plataformaInfoService) : ControllerBase
{
    [HttpGet("info")]
    [SwaggerOperation(Summary = "Info del producto",
        Description = "Nombre, planes, días de gracia y campos del alta y la edición: con esto la consola de superadmin arma sus pantallas.")]
    public ActionResult<BaseResponse<PlataformaInfoDto>> Info()
        => Ok(BaseResponse<PlataformaInfoDto>.Ok(plataformaInfoService.Obtener()));
}
