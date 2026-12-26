using Application.Interfaces;
using Application.UseCases.Auth;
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
}
