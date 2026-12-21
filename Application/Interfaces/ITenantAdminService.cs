using Shared.DTOs.Plataforma;

namespace Application.Interfaces;

/// <summary>
/// Operaciones de plataforma del superadmin sobre las cuentas (tenants). Es el contrato que usa la
/// consola de superadmin común a todas las apps de MTDev: mantenerlo igual en cada producto.
/// </summary>
public interface ITenantAdminService
{
    Task<TenantDto> CrearAsync(TenantCrearDto dto, CancellationToken cancellationToken = default);
    Task<List<TenantDto>> ListarAsync(TenantFiltroDto? filtro = null, CancellationToken cancellationToken = default);
    Task<TenantDetalleDto> ObtenerAsync(int id, CancellationToken cancellationToken = default);
    Task<TenantDetalleDto> EditarAsync(int id, TenantEditarDto dto, CancellationToken cancellationToken = default);
    Task SuspenderAsync(int id, string? motivo = null, CancellationToken cancellationToken = default);
    Task ReactivarAsync(int id, CancellationToken cancellationToken = default);
    Task<List<PagoSuscripcionDto>> ListarPagosAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Registra el cobro y corre el vencimiento; si la cuenta estaba suspendida por falta de pago, la reactiva.</summary>
    Task<PagoSuscripcionDto> RegistrarPagoAsync(int id, RegistrarPagoDto dto, CancellationToken cancellationToken = default);

    /// <summary>Le pone una clave nueva a un usuario de la cuenta (ej. el profesional se la olvidó).</summary>
    Task ResetearClaveAsync(int id, int usuarioId, string nuevaPassword, CancellationToken cancellationToken = default);

    /// <summary>Cambia el email con el que entra un usuario del tenant (único global). 409 si ya lo usa otro.</summary>
    Task<TenantUsuarioDto> CambiarEmailUsuarioAsync(int id, int usuarioId, string nuevoEmail, CancellationToken cancellationToken = default);

    /// <summary>Vincula la cuenta a un teléfono de Wabix Gateway (null = desvincular). Valida que exista.</summary>
    Task<TenantDto> VincularWhatsappAsync(int id, int? telefonoId, CancellationToken cancellationToken = default);
}
