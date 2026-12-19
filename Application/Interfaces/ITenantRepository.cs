using Application.UseCases.Whatsapp;
using Domain.Entities;

namespace Application.Interfaces;

/// <summary>Persistencia de las entidades de plataforma (Tenant, PagoSuscripcion).</summary>
public interface ITenantRepository
{
    /// <summary>
    /// Crea el tenant + su primer consultorio (sucursal) + su admin + su configuración,
    /// en una sola transacción.
    /// </summary>
    Task<Tenant> CrearConAdminAsync(Tenant tenant, Sucursal sucursal, Usuario admin, Configuracion configuracion, CancellationToken cancellationToken = default);

    Task<List<Tenant>> ListarAsync(CancellationToken cancellationToken = default);

    /// <summary>Trae el tenant trackeado; null si no existe.</summary>
    Task<Tenant?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Usuarios de la cuenta (sin filtro de tenant: el superadmin no tiene uno), sin trackear.</summary>
    Task<List<Usuario>> UsuariosAsync(int tenantId, CancellationToken cancellationToken = default);

    /// <summary>Un usuario de esa cuenta, trackeado; null si no existe o es de otra cuenta.</summary>
    Task<Usuario?> UsuarioAsync(int tenantId, int usuarioId, CancellationToken cancellationToken = default);

    /// <summary>Cobros de la cuenta, el más nuevo primero.</summary>
    Task<List<PagoSuscripcion>> PagosAsync(int tenantId, CancellationToken cancellationToken = default);

    /// <summary>Cuentas activas con la gracia vencida a <paramref name="ahora"/>, trackeadas (las suspende el worker).</summary>
    Task<List<Tenant>> ActivasConGraciaVencidaAsync(DateTime ahora, CancellationToken cancellationToken = default);

    /// <summary>Suma un pago de suscripción al scope. El TenantId lo setea el servicio.</summary>
    void AgregarPago(PagoSuscripcion pago);

    /// <summary>True si el email ya está usado por algún usuario (chequeo GLOBAL, sin filtro de tenant).</summary>
    Task<bool> EmailUsuarioEnUsoAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Nombre, estado, teléfono y términos de la cuenta; null si no existe.</summary>
    Task<TenantWhatsappInfo?> WhatsappInfoAsync(int tenantId, CancellationToken cancellationToken = default);

    /// <summary>Lo mismo para varias cuentas (lo usan los workers).</summary>
    Task<List<TenantWhatsappInfo>> WhatsappInfoAsync(IReadOnlyCollection<int> tenantIds, CancellationToken cancellationToken = default);

    /// <summary>Cuenta dueña de un número de la API oficial (phone_number_id de Meta). Null si ninguna.</summary>
    Task<int?> IdPorWhatsappOficialAsync(string phoneNumberId, CancellationToken cancellationToken = default);
}
