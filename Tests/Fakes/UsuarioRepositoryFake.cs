using Application.Interfaces;
using Application.UseCases.Auth;

namespace Tests.Fakes;

/// <summary>Fake de IUsuarioRepository: las cuentas de cada persona se cargan a mano.</summary>
public class UsuarioRepositoryFake : IUsuarioRepository
{
    public List<(int AccesoId, CuentaDeAcceso Cuenta)> Cuentas { get; } = [];

    public void AgregarCuenta(int accesoId, int tenantId, string nombre = "Cuenta", string estado = "activo",
        bool activo = true, bool aceptada = true, string rol = "admin", int? usuarioId = null)
        => Cuentas.Add((accesoId, new CuentaDeAcceso(usuarioId ?? Cuentas.Count + 1, tenantId, rol, activo,
            aceptada ? new DateTime(2026, 1, 1) : null, nombre, "psicologia", estado, "lavanda")));

    public Task<List<CuentaDeAcceso>> CuentasDeAccesoAsync(int accesoId, CancellationToken cancellationToken = default)
        => Task.FromResult(Cuentas.Where(c => c.AccesoId == accesoId).Select(c => c.Cuenta).ToList());

    /// <summary>Nombres por id para NombresAsync.</summary>
    public Dictionary<int, string> Nombres { get; } = [];

    public Task<Dictionary<int, string>> NombresAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default)
        => Task.FromResult(Nombres.Where(kv => ids.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value));

    public Task<bool> ExisteActivoAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(Cuentas.Any(c => c.Cuenta.UsuarioId == id && c.Cuenta.UsuarioActivo));
}
