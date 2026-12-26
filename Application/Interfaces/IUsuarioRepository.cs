using Application.UseCases.Auth;
using Domain.Entities;

namespace Application.Interfaces;

public interface IUsuarioRepository
{
    /// <summary>
    /// Todas las cuentas de una persona, con el estado de la cuenta y su color. SALTEA el global query
    /// filter: se usa en el login y al elegir o cambiar de cuenta, cuando todavía no hay (o hay otra) cuenta
    /// en contexto. Incluye las inactivas y las invitaciones pendientes; quien llama decide.
    /// </summary>
    Task<List<CuentaDeAcceso>> CuentasDeAccesoAsync(int accesoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Existe, está activo y pertenece al tenant actual (filtro global aplicado).
    /// Usado para validar referencias cruzadas (ej. quién atiende un turno).
    /// </summary>
    Task<bool> ExisteActivoAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Nombre de cada usuario pedido (del tenant actual, filtro global aplicado), activo o no.
    /// Ids vacíos: diccionario vacío sin consultar.
    /// </summary>
    Task<Dictionary<int, string>> NombresAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken = default);

    // ---------- Equipo de la cuenta (TUR-3), con el filtro de tenant ----------

    /// <summary>Todas las personas de la cuenta actual (activas, desactivadas e invitadas), con su Acceso.</summary>
    Task<List<Usuario>> ListarEquipoAsync(CancellationToken cancellationToken = default);

    /// <summary>Usuario de la cuenta actual con su Acceso, trackeado; null si no existe o es de otra cuenta.</summary>
    Task<Usuario?> GetConAccesoAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>El Usuario de esa persona en la cuenta actual, si ya está (en cualquier estado).</summary>
    Task<Usuario?> GetPorAccesoAsync(int accesoId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cuántos Usuarios tiene cada persona en TODAS las cuentas (activos, desactivados e invitados). SALTEA el
    /// filtro: es lo que decide si la profesional puede resetearle la clave a alguien del equipo.
    /// </summary>
    Task<Dictionary<int, int>> CantidadCuentasAsync(IReadOnlyCollection<int> accesoIds, CancellationToken cancellationToken = default);

    // ---------- Invitaciones (sin cuenta en contexto: saltean el filtro) ----------

    /// <summary>Invitación pendiente (activa, sin aceptar) de esa persona, trackeada; null si no es suya o ya no está pendiente.</summary>
    Task<Usuario?> GetInvitacionAsync(int usuarioId, int accesoId, CancellationToken cancellationToken = default);

    void Agregar(Usuario usuario);

    /// <summary>Solo para invitaciones que nunca se aceptaron: a quien ya trabajó se lo desactiva.</summary>
    void Quitar(Usuario usuario);
}
