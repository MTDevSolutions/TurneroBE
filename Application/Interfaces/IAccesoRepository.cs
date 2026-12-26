using Domain.Entities;

namespace Application.Interfaces;

/// <summary>Personas que entran (TUR-2). Plataforma: sin filtro de tenant.</summary>
public interface IAccesoRepository
{
    /// <summary>Por email (ya en minúsculas), trackeado; null si no existe.</summary>
    Task<Acceso?> GetByEmailAsync(string email, CancellationToken cancellationToken = default);

    /// <summary>Por id, trackeado; null si no existe.</summary>
    Task<Acceso?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>True si otra persona ya usa ese email (en minúsculas).</summary>
    Task<bool> EmailEnUsoAsync(string email, int? excluirId = null, CancellationToken cancellationToken = default);

    void Agregar(Acceso acceso);
}
