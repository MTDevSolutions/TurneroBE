namespace Application.Interfaces;

/// <summary>
/// Si un usuario sigue habilitado en su cuenta (activo, con la invitación aceptada y la persona activa).
/// Lo consulta el middleware en cada request con token de cuenta, para que desactivar a alguien valga
/// enseguida y no recién cuando vence su token (TUR-3).
/// </summary>
public interface IUsuarioEstadoService
{
    Task<bool> EstaHabilitadoAsync(int usuarioId, CancellationToken cancellationToken = default);

    /// <summary>Limpia el caché del usuario (llamar al desactivarlo o reactivarlo).</summary>
    void InvalidarCache(int usuarioId);
}
