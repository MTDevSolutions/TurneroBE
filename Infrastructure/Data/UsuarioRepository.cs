using Application.Interfaces;
using Application.UseCases.Auth;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

public class UsuarioRepository(TurneroContext context) : IUsuarioRepository
{
    // Login y cambio de cuenta: sin tenant en contexto (o con otro), así que sin query filter.
    public async Task<List<CuentaDeAcceso>> CuentasDeAccesoAsync(int accesoId, CancellationToken cancellationToken = default)
        => await (
                from u in context.Usuarios.IgnoreQueryFilters()
                join t in context.Tenants on u.TenantId equals t.Id
                join c in context.Configuraciones.IgnoreQueryFilters() on u.TenantId equals c.TenantId into conf
                from c in conf.DefaultIfEmpty()
                where u.AccesoId == accesoId
                select new CuentaDeAcceso(u.Id, u.TenantId, u.Rol, u.Activo, u.AceptadoEn, t.Nombre, t.Especialidad,
                    t.Estado, c != null ? c.ColorPrincipal : null))
            .AsNoTracking()
            .ToListAsync(cancellationToken);

    public async Task<bool> ExisteActivoAsync(int id, CancellationToken cancellationToken = default)
        => await context.Usuarios.AnyAsync(u => u.Id == id && u.Activo, cancellationToken);

    public async Task<Dictionary<int, string>> NombresAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
            return [];

        return await context.Usuarios
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Acceso.Nombre, cancellationToken);
    }

    // ---------- Equipo (TUR-3): con el filtro de tenant ----------

    public async Task<List<Usuario>> ListarEquipoAsync(CancellationToken cancellationToken = default)
        => await context.Usuarios.Include(u => u.Acceso).AsNoTracking().ToListAsync(cancellationToken);

    public async Task<Usuario?> GetConAccesoAsync(int id, CancellationToken cancellationToken = default)
        => await context.Usuarios.Include(u => u.Acceso).FirstOrDefaultAsync(u => u.Id == id, cancellationToken);

    public async Task<Usuario?> GetPorAccesoAsync(int accesoId, CancellationToken cancellationToken = default)
        => await context.Usuarios.FirstOrDefaultAsync(u => u.AccesoId == accesoId, cancellationToken);

    // Todas las cuentas: sin filtro, a propósito (ver la interfaz).
    public async Task<Dictionary<int, int>> CantidadCuentasAsync(IReadOnlyCollection<int> accesoIds, CancellationToken cancellationToken = default)
    {
        if (accesoIds.Count == 0)
            return [];

        return await context.Usuarios.IgnoreQueryFilters()
            .Where(u => accesoIds.Contains(u.AccesoId))
            .GroupBy(u => u.AccesoId)
            .Select(g => new { AccesoId = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(x => x.AccesoId, x => x.Cantidad, cancellationToken);
    }

    // ---------- Invitaciones: la persona todavía no está en esa cuenta, así que sin filtro ----------

    public async Task<Usuario?> GetInvitacionAsync(int usuarioId, int accesoId, CancellationToken cancellationToken = default)
        => await context.Usuarios.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == usuarioId && u.AccesoId == accesoId && u.Activo && u.AceptadoEn == null, cancellationToken);

    public void Agregar(Usuario usuario) => context.Usuarios.Add(usuario);

    public void Quitar(Usuario usuario) => context.Usuarios.Remove(usuario);
}
