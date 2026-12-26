using Application.Interfaces;
using Application.UseCases.Auth;
using Domain.Entities;

namespace Tests.Fakes;

/// <summary>
/// Fake de IUsuarioRepository. Guarda Usuarios de todas las cuentas; los métodos "del equipo" filtran por
/// <see cref="TenantActual"/> (como el global query filter) y los de login/invitaciones no.
/// </summary>
public class UsuarioRepositoryFake(int tenantActual = 1) : IUsuarioRepository
{
    public int TenantActual { get; set; } = tenantActual;
    public List<Usuario> Usuarios { get; } = [];

    /// <summary>Nombre y estado de cada cuenta, para armar las CuentaDeAcceso.</summary>
    public Dictionary<int, (string Nombre, string Estado)> Tenants { get; } = [];

    /// <summary>Nombres por id para NombresAsync.</summary>
    public Dictionary<int, string> Nombres { get; } = [];

    public Usuario AgregarCuenta(int accesoId, int tenantId, string nombre = "Cuenta", string estado = "activo",
        bool activo = true, bool aceptada = true, string rol = "admin", int? usuarioId = null, Acceso? acceso = null)
    {
        Tenants[tenantId] = (nombre, estado);
        var u = new Usuario
        {
            Id = usuarioId ?? SiguienteId(),
            TenantId = tenantId,
            AccesoId = accesoId,
            Acceso = acceso ?? new Acceso { Id = accesoId, Nombre = $"Persona {accesoId}", Email = $"p{accesoId}@x.com", PasswordHash = "h" },
            Rol = rol,
            Activo = activo,
            AceptadoEn = aceptada ? new DateTime(2026, 1, 1) : null,
            SucursalId = 1
        };
        Usuarios.Add(u);
        return u;
    }

    private int SiguienteId() => Usuarios.Count == 0 ? 1 : Usuarios.Max(u => u.Id) + 1;

    public Task<List<CuentaDeAcceso>> CuentasDeAccesoAsync(int accesoId, CancellationToken cancellationToken = default)
        => Task.FromResult(Usuarios.Where(u => u.AccesoId == accesoId).Select(u =>
        {
            var (nombre, estado) = Tenants.GetValueOrDefault(u.TenantId, ("Cuenta", "activo"));
            return new CuentaDeAcceso(u.Id, u.TenantId, u.Rol, u.Activo, u.AceptadoEn, nombre, "psicologia", estado, "lavanda");
        }).ToList());

    public Task<Dictionary<int, string>> NombresAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default)
        => Task.FromResult(Nombres.Where(kv => ids.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value));

    public Task<bool> ExisteActivoAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(DeLaCuenta().Any(u => u.Id == id && u.Activo));

    // ---------- Equipo: solo la cuenta actual ----------

    private IEnumerable<Usuario> DeLaCuenta() => Usuarios.Where(u => u.TenantId == TenantActual);

    public Task<List<Usuario>> ListarEquipoAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(DeLaCuenta().ToList());

    public Task<Usuario?> GetConAccesoAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(DeLaCuenta().FirstOrDefault(u => u.Id == id));

    public Task<Usuario?> GetPorAccesoAsync(int accesoId, CancellationToken cancellationToken = default)
        => Task.FromResult(DeLaCuenta().FirstOrDefault(u => u.AccesoId == accesoId));

    public Task<Dictionary<int, int>> CantidadCuentasAsync(IReadOnlyCollection<int> accesoIds, CancellationToken cancellationToken = default)
        => Task.FromResult(Usuarios.Where(u => accesoIds.Contains(u.AccesoId))
            .GroupBy(u => u.AccesoId).ToDictionary(g => g.Key, g => g.Count()));

    // ---------- Invitaciones: todas las cuentas ----------

    public Task<Usuario?> GetInvitacionAsync(int usuarioId, int accesoId, CancellationToken cancellationToken = default)
        => Task.FromResult(Usuarios.FirstOrDefault(u => u.Id == usuarioId && u.AccesoId == accesoId && u.Activo && u.AceptadoEn == null));

    public void Agregar(Usuario usuario)
    {
        // Como el TurneroContext: el TenantId sale de la cuenta en contexto.
        usuario.TenantId = TenantActual;
        usuario.Id = SiguienteId();
        if (usuario.AccesoId == 0)
            usuario.AccesoId = usuario.Acceso.Id;
        Usuarios.Add(usuario);
    }

    public void Quitar(Usuario usuario) => Usuarios.Remove(usuario);
}
