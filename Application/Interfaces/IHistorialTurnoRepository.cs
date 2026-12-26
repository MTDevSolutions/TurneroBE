using Domain.Entities;

namespace Application.Interfaces;

/// <summary>Historial de cambios de los turnos. Solo se agregan filas.</summary>
public interface IHistorialTurnoRepository
{
    /// <summary>Cambios del turno de la cuenta, del más nuevo al más viejo, con el usuario que los hizo.</summary>
    Task<List<HistorialTurno>> ListarPorTurnoAsync(int turnoId, CancellationToken cancellationToken = default);

    void Agregar(HistorialTurno fila);
}
