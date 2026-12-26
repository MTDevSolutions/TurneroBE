using Application.Interfaces;
using Application.UseCases.Whatsapp;
using Domain.Entities;
using Shared.Constantes;

namespace Tests.Fakes;

/// <summary>Fake in-memory de ITenantRepository.</summary>
public class TenantRepositoryFake : ITenantRepository
{
    private readonly List<Tenant> _tenants = [];

    public HashSet<string> EmailsEnUso { get; } = new(StringComparer.OrdinalIgnoreCase);
    public List<PagoSuscripcion> Pagos { get; } = [];

    /// <summary>Lo último que se mandó a CrearConAdminAsync, para assertar qué se armó.</summary>
    public (Tenant Tenant, Sucursal Sucursal, Usuario Admin, Configuracion Configuracion)? UltimoAlta { get; private set; }

    public Tenant Agregar(Tenant tenant)
    {
        _tenants.Add(tenant);
        return tenant;
    }

    public Task<Tenant> CrearConAdminAsync(Tenant tenant, Sucursal sucursal, Usuario admin, Configuracion configuracion, CancellationToken cancellationToken = default)
    {
        tenant.Id = _tenants.Count + 1;
        sucursal.TenantId = admin.TenantId = configuracion.TenantId = tenant.Id;
        _tenants.Add(tenant);
        UltimoAlta = (tenant, sucursal, admin, configuracion);
        return Task.FromResult(tenant);
    }

    public Task<List<Tenant>> ListarAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(_tenants.ToList());

    public Task<Tenant?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(_tenants.FirstOrDefault(t => t.Id == id));

    public List<Usuario> Usuarios { get; } = [];

    public Task<List<Usuario>> UsuariosAsync(int tenantId, CancellationToken cancellationToken = default)
        => Task.FromResult(Usuarios.Where(u => u.TenantId == tenantId).OrderBy(u => u.Acceso.Nombre).ToList());

    public Task<Usuario?> UsuarioAsync(int tenantId, int usuarioId, CancellationToken cancellationToken = default)
        => Task.FromResult(Usuarios.FirstOrDefault(u => u.TenantId == tenantId && u.Id == usuarioId));

    public Task<List<PagoSuscripcion>> PagosAsync(int tenantId, CancellationToken cancellationToken = default)
        => Task.FromResult(Pagos.Where(p => p.TenantId == tenantId)
            .OrderByDescending(p => p.PeriodoHasta).ThenByDescending(p => p.Id).ToList());

    public Task<List<Tenant>> ActivasConGraciaVencidaAsync(DateTime ahora, CancellationToken cancellationToken = default)
        => Task.FromResult(_tenants
            .Where(t => t.Estado == CteEstadosTenant.Activo && t.FechaFinGracia != null && t.FechaFinGracia < ahora)
            .ToList());

    public void AgregarPago(PagoSuscripcion pago) => Pagos.Add(pago);

    public Task<bool> EmailUsuarioEnUsoAsync(string email, CancellationToken cancellationToken = default)
        => Task.FromResult(EmailsEnUso.Contains(email));

    public Task<TenantWhatsappInfo?> WhatsappInfoAsync(int tenantId, CancellationToken cancellationToken = default)
        => Task.FromResult(_tenants.Where(t => t.Id == tenantId).Select(Info).FirstOrDefault());

    public Task<List<TenantWhatsappInfo>> WhatsappInfoAsync(IReadOnlyCollection<int> tenantIds, CancellationToken cancellationToken = default)
        => Task.FromResult(_tenants.Where(t => tenantIds.Contains(t.Id)).Select(Info).ToList());

    private static TenantWhatsappInfo Info(Tenant t)
        => new(t.Id, t.Nombre, t.Estado, t.WhatsappTelefonoId, t.TerminosVersionAceptada, t.WhatsappOficialPhoneNumberId);

    public Task<int?> IdPorWhatsappOficialAsync(string phoneNumberId, CancellationToken cancellationToken = default)
        => Task.FromResult(_tenants.Where(t => t.WhatsappOficialPhoneNumberId == phoneNumberId).Select(t => (int?)t.Id).FirstOrDefault());
}
