using Application.Interfaces;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace Infrastructure.Services;

/// <summary>
/// Si un usuario sigue habilitado en su cuenta (TUR-3). Se cachea poco (30 s) y desactivar o reactivar limpia
/// el caché, así que en una sola instancia de la API vale enseguida. Sin filtro de tenant: se consulta por id.
/// </summary>
public class UsuarioEstadoService(TurneroContext context, IMemoryCache cache) : IUsuarioEstadoService
{
    private const string CacheKey = "usuario_habilitado_{0}";
    private static readonly TimeSpan Duracion = TimeSpan.FromSeconds(30);

    public async Task<bool> EstaHabilitadoAsync(int usuarioId, CancellationToken cancellationToken = default)
    {
        var key = string.Format(CacheKey, usuarioId);
        if (cache.TryGetValue(key, out bool habilitado))
            return habilitado;

        habilitado = await context.Usuarios.IgnoreQueryFilters()
            .AnyAsync(u => u.Id == usuarioId && u.Activo && u.AceptadoEn != null && u.Acceso.Activo, cancellationToken);

        cache.Set(key, habilitado, Duracion);
        return habilitado;
    }

    public void InvalidarCache(int usuarioId) => cache.Remove(string.Format(CacheKey, usuarioId));
}
