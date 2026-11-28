using Application.Interfaces;
using Domain.Entities;

namespace Tests.Fakes;

/// <summary>Fake in-memory de ISerieTurnoRepository.</summary>
public class SerieTurnoRepositoryFake : ISerieTurnoRepository
{
    public List<SerieTurno> Series { get; } = [];

    public void Agregar(SerieTurno serie)
    {
        serie.Id = Series.Count + 1;
        Series.Add(serie);
    }

    public Task<SerieTurno?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(Series.FirstOrDefault(s => s.Id == id));

    public Task<List<SerieTurno>> ListarParaExtenderAsync(DateTime limiteUtc, int maximo, CancellationToken cancellationToken = default)
        => Task.FromResult(Series
            .Where(s => s.Activa && s.ProximoInicio != null && s.ProximoInicio < limiteUtc)
            .OrderBy(s => s.ProximoInicio)
            .Take(maximo)
            .ToList());
}
