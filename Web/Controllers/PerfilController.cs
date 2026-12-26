using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.Constantes;
using Shared.DTOs.Perfil;
using Shared.Responses;
using Swashbuckle.AspNetCore.Annotations;

namespace Web.Controllers;

/// <summary>Mi perfil (TUR-5): titular o secretaria, sobre sí mismo.</summary>
[ApiController]
[Route("api/perfil")]
[Authorize(Policy = CteSeguridad.PolicyTenant)]
[Tags("Mi perfil")]
public class PerfilController(IPerfilService perfilService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Mi perfil", Description = "Nombre y email de la persona; celular y avisos en esta cuenta.")]
    public async Task<ActionResult<BaseResponse<PerfilDto>>> Obtener(CancellationToken cancellationToken)
        => Ok(BaseResponse<PerfilDto>.Ok(await perfilService.ObtenerAsync(cancellationToken)));

    [HttpPut]
    [SwaggerOperation(Summary = "Editar mi perfil",
        Description = "El nombre vale para todas mis cuentas. Celular y \"recibe avisos\" son de esta cuenta. " +
                      "400 si el titular quiere avisos sin celular.")]
    public async Task<ActionResult<BaseResponse<PerfilDto>>> Editar([FromBody] PerfilEditarDto dto, CancellationToken cancellationToken)
        => Ok(BaseResponse<PerfilDto>.Ok(await perfilService.EditarAsync(dto, cancellationToken), "Perfil guardado.", true));
}
