using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.Constantes;
using Shared.DTOs.Equipo;
using Shared.Responses;
using Swashbuckle.AspNetCore.Annotations;

namespace Web.Controllers;

/// <summary>
/// El equipo de la cuenta (TUR-3): el titular suma a su secretaria y la administra. Solo rol admin.
/// Nombre y email son de la persona y valen para todas sus cuentas: acá no se cambian.
/// </summary>
[ApiController]
[Route("api/usuarios")]
[Authorize(Policy = CteSeguridad.PolicyAdminCuenta)]
[Tags("Equipo")]
public class EquipoController(IEquipoService equipoService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Equipo de la cuenta",
        Description = "Las personas de la cuenta: activas, desactivadas e invitaciones pendientes. Dice a quién se le puede resetear la clave.")]
    public async Task<ActionResult<BaseResponse<List<MiembroEquipoDto>>>> Listar(CancellationToken cancellationToken)
        => Ok(BaseResponse<List<MiembroEquipoDto>>.Ok(await equipoService.ListarAsync(cancellationToken)));

    [HttpPost]
    [SwaggerOperation(Summary = "Sumar secretaria",
        Description = "Email nuevo: crea la persona con una clave temporal que se devuelve UNA sola vez (la cambia al entrar). " +
                      "Email que ya existe en Turnix: queda una invitación que la persona acepta al entrar. 409 si ya está en la cuenta.")]
    public async Task<ActionResult<BaseResponse<SumarMiembroResultadoDto>>> Sumar([FromBody] SumarMiembroDto dto, CancellationToken cancellationToken)
    {
        var r = await equipoService.SumarAsync(dto, cancellationToken);
        var mensaje = r.Invitacion
            ? $"Le mandamos la invitación a {r.Miembro.Nombre}: la ve cuando entra a Turnix."
            : $"{r.Miembro.Nombre} ya está en tu equipo.";
        return Ok(BaseResponse<SumarMiembroResultadoDto>.Ok(r, mensaje, true));
    }

    [HttpPut("{id:int}")]
    [SwaggerOperation(Summary = "Editar celular", Description = "Solo el celular de esa persona en esta cuenta.")]
    public async Task<ActionResult<BaseResponse<MiembroEquipoDto>>> Editar(int id, [FromBody] EditarMiembroDto dto, CancellationToken cancellationToken)
        => Ok(BaseResponse<MiembroEquipoDto>.Ok(await equipoService.EditarAsync(id, dto, cancellationToken), "Guardado.", true));

    [HttpPost("{id:int}/desactivar")]
    [SwaggerOperation(Summary = "Desactivar", Description = "Deja de poder entrar a esta cuenta enseguida. No se puede con el titular ni con uno mismo.")]
    public async Task<ActionResult<BaseResponse<MiembroEquipoDto>>> Desactivar(int id, CancellationToken cancellationToken)
        => Ok(BaseResponse<MiembroEquipoDto>.Ok(await equipoService.DesactivarAsync(id, cancellationToken), "Desactivada.", true));

    [HttpPost("{id:int}/reactivar")]
    [SwaggerOperation(Summary = "Reactivar")]
    public async Task<ActionResult<BaseResponse<MiembroEquipoDto>>> Reactivar(int id, CancellationToken cancellationToken)
        => Ok(BaseResponse<MiembroEquipoDto>.Ok(await equipoService.ReactivarAsync(id, cancellationToken), "Reactivada.", true));

    [HttpPost("{id:int}/clave")]
    [SwaggerOperation(Summary = "Generar clave temporal",
        Description = "Solo si esa persona no trabaja (ni está invitada) en ninguna otra cuenta: si no, 409 y la resetea el soporte. " +
                      "La clave se devuelve una sola vez y la tiene que cambiar al entrar.")]
    public async Task<ActionResult<BaseResponse<ClaveTemporalDto>>> ResetearClave(int id, CancellationToken cancellationToken)
        => Ok(BaseResponse<ClaveTemporalDto>.Ok(await equipoService.ResetearClaveAsync(id, cancellationToken)));

    [HttpDelete("{id:int}")]
    [SwaggerOperation(Summary = "Cancelar invitación", Description = "Solo invitaciones pendientes. A quien ya aceptó se lo desactiva (409).")]
    public async Task<ActionResult<BaseResponse<string>>> CancelarInvitacion(int id, CancellationToken cancellationToken)
    {
        await equipoService.CancelarInvitacionAsync(id, cancellationToken);
        return Ok(BaseResponse<string>.Ok(null, "Invitación cancelada.", true));
    }
}
