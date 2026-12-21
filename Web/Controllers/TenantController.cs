using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Shared.DTOs.Plataforma;
using Shared.Responses;
using Swashbuckle.AspNetCore.Annotations;

namespace Web.Controllers;

[ApiController]
[Route("api/tenants")]
[Authorize(Policy = "Superadmin")]
[Tags("Tenants (plataforma)")]
public class TenantController(ITenantAdminService tenantAdminService) : ControllerBase
{
    [HttpGet]
    [SwaggerOperation(Summary = "Listar tenants",
        Description = "Cuentas de la plataforma, filtrables por estado, situación de pago (sin_fecha, al_dia, por_vencer, en_gracia, vencida) y nombre.")]
    public async Task<ActionResult<BaseResponse<List<TenantDto>>>> Listar([FromQuery] TenantFiltroDto filtro, CancellationToken cancellationToken)
        => Ok(BaseResponse<List<TenantDto>>.Ok(await tenantAdminService.ListarAsync(filtro, cancellationToken)));

    [HttpGet("{id:int}")]
    [SwaggerOperation(Summary = "Detalle de tenant", Description = "Datos de la cuenta, sus usuarios, sus cobros y los datos propios de Turnix.")]
    public async Task<ActionResult<BaseResponse<TenantDetalleDto>>> Obtener(int id, CancellationToken cancellationToken)
        => Ok(BaseResponse<TenantDetalleDto>.Ok(await tenantAdminService.ObtenerAsync(id, cancellationToken)));

    [HttpPut("{id:int}")]
    [SwaggerOperation(Summary = "Editar tenant",
        Description = "Nombre, especialidad, plan y vencimiento. Sin vencimiento no se suspende sola; sin fin de gracia, se calcula con los días de gracia.")]
    public async Task<ActionResult<BaseResponse<TenantDetalleDto>>> Editar(int id, [FromBody] TenantEditarDto dto, CancellationToken cancellationToken)
        => Ok(BaseResponse<TenantDetalleDto>.Ok(await tenantAdminService.EditarAsync(id, dto, cancellationToken), "Cuenta actualizada.", true));

    [HttpPost]
    [SwaggerOperation(Summary = "Alta de cuenta", Description = "Crea el tenant + su primer consultorio + el profesional como admin + su configuración.")]
    public async Task<ActionResult<BaseResponse<TenantDto>>> Crear([FromBody] TenantCrearDto dto, CancellationToken cancellationToken)
    {
        var creado = await tenantAdminService.CrearAsync(dto, cancellationToken);
        return Ok(BaseResponse<TenantDto>.Ok(creado, $"Cuenta '{creado.Nombre}' creada.", true));
    }

    [HttpPost("{id:int}/suspender")]
    [SwaggerOperation(Summary = "Suspender tenant", Description = "Bloquea el acceso de la cuenta (sin borrar datos). El motivo es opcional y queda guardado.")]
    public async Task<ActionResult<BaseResponse<string>>> Suspender(int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] SuspenderTenantDto? dto, CancellationToken cancellationToken)
    {
        await tenantAdminService.SuspenderAsync(id, dto?.Motivo, cancellationToken);
        return Ok(BaseResponse<string>.Ok("suspendido", "Tenant suspendido.", true));
    }

    [HttpPost("{id:int}/reactivar")]
    [SwaggerOperation(Summary = "Reactivar tenant", Description = "Restaura el acceso de la cuenta. 409 si tiene la gracia vencida: primero el cobro o un vencimiento nuevo.")]
    public async Task<ActionResult<BaseResponse<string>>> Reactivar(int id, CancellationToken cancellationToken)
    {
        await tenantAdminService.ReactivarAsync(id, cancellationToken);
        return Ok(BaseResponse<string>.Ok("activo", "Tenant reactivado.", true));
    }

    [HttpGet("{id:int}/pagos")]
    [SwaggerOperation(Summary = "Listar cobros", Description = "Cobros de la cuenta, el más nuevo primero.")]
    public async Task<ActionResult<BaseResponse<List<PagoSuscripcionDto>>>> ListarPagos(int id, CancellationToken cancellationToken)
        => Ok(BaseResponse<List<PagoSuscripcionDto>>.Ok(await tenantAdminService.ListarPagosAsync(id, cancellationToken)));

    [HttpPost("{id:int}/pagos")]
    [SwaggerOperation(Summary = "Registrar cobro",
        Description = "Registra un pago de suscripción. El vencimiento pasa al día siguiente del período pagado (si es posterior al actual) y, si la cuenta estaba suspendida por falta de pago, se reactiva.")]
    public async Task<ActionResult<BaseResponse<PagoSuscripcionDto>>> RegistrarPago(int id, [FromBody] RegistrarPagoDto dto, CancellationToken cancellationToken)
    {
        var pago = await tenantAdminService.RegistrarPagoAsync(id, dto, cancellationToken);
        return Ok(BaseResponse<PagoSuscripcionDto>.Ok(pago, "Cobro registrado.", true));
    }

    [HttpPost("{id:int}/usuarios/{usuarioId:int}/clave")]
    [SwaggerOperation(Summary = "Resetear clave", Description = "Le pone una clave nueva a un usuario de la cuenta.")]
    public async Task<ActionResult<BaseResponse<string>>> ResetearClave(int id, int usuarioId, [FromBody] ResetearClaveDto dto, CancellationToken cancellationToken)
    {
        await tenantAdminService.ResetearClaveAsync(id, usuarioId, dto.NuevaPassword, cancellationToken);
        return Ok(BaseResponse<string>.Ok("ok", "Clave actualizada.", true));
    }

    [HttpPut("{id:int}/usuarios/{usuarioId:int}/email")]
    [SwaggerOperation(Summary = "Cambiar email de un usuario",
        Description = "Cambia el email con el que entra el usuario (único global; la clave no cambia). 404 si el usuario no es de ese tenant, 409 si otro ya usa ese email.")]
    public async Task<ActionResult<BaseResponse<TenantUsuarioDto>>> CambiarEmailUsuario(int id, int usuarioId, [FromBody] CambiarEmailUsuarioDto dto, CancellationToken cancellationToken)
    {
        var usuario = await tenantAdminService.CambiarEmailUsuarioAsync(id, usuarioId, dto.Email, cancellationToken);
        return Ok(BaseResponse<TenantUsuarioDto>.Ok(usuario, "Email actualizado.", true));
    }

    [HttpPut("{id:int}/whatsapp")]
    [SwaggerOperation(Summary = "Vincular WhatsApp",
        Description = "Vincula la cuenta a un teléfono de Wabix Gateway (null = desvincular). En el gateway, la Etiqueta del teléfono tiene que ser el id de la cuenta. 404 si el teléfono no existe, 409 si ya es de otra cuenta.")]
    public async Task<ActionResult<BaseResponse<TenantDto>>> VincularWhatsapp(int id, [FromBody] TenantWhatsappDto dto, CancellationToken cancellationToken)
    {
        var tenant = await tenantAdminService.VincularWhatsappAsync(id, dto.TelefonoId, cancellationToken);
        var mensaje = dto.TelefonoId is null ? "WhatsApp desvinculado." : "WhatsApp vinculado.";
        return Ok(BaseResponse<TenantDto>.Ok(tenant, mensaje, true));
    }
}
