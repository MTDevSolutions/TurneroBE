using Application.Interfaces;
using Domain.Entities;

namespace Tests.Fakes;

/// <summary>Fake in-memory de IHistorialTurnoRepository. El TurnoId se lee del turno al consultar: en un
/// alta el turno recién recibe su Id al "guardarse" en el fake de turnos.</summary>
public class HistorialTurnoRepositoryFake : IHistorialTurnoRepository
{
    public List<HistorialTurno> Filas { get; } = [];

    /// <summary>Filas de un turno, en el orden en que se anotaron.</summary>
    public List<HistorialTurno> DelTurno(int turnoId) => Filas.Where(f => (f.Turno?.Id ?? f.TurnoId) == turnoId).ToList();

    public Task<List<HistorialTurno>> ListarPorTurnoAsync(int turnoId, CancellationToken cancellationToken = default)
        => Task.FromResult(DelTurno(turnoId).OrderByDescending(f => f.Fecha).ThenByDescending(f => f.Id).ToList());

    public void Agregar(HistorialTurno fila)
    {
        fila.Id = Filas.Count + 1;
        Filas.Add(fila);
    }
}
