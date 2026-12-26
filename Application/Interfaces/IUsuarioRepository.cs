using Application.UseCases.Auth;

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
}
