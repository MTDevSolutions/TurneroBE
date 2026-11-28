using Application.Interfaces;
using Domain.Entities;

namespace Tests.Fakes;

/// <summary>Fake in-memory de IFeriadoRepository (los días propios son todos de la cuenta del test).</summary>
public class FeriadoRepositoryFake : IFeriadoRepository
{
    public List<Feriado> Feriados { get; } = [];
    public List<DiaNoLaborable> Propios { get; } = [];

    public Task<List<Feriado>> ListarAnioAsync(int anio, CancellationToken cancellationToken = default)
        => Task.FromResult(Feriados.Where(f => f.Fecha.Year == anio).ToList());

    public void Agregar(Feriado feriado) { feriado.Id = Feriados.Count + 100; Feriados.Add(feriado); }
    public void Quitar(Feriado feriado) => Feriados.Remove(feriado);

    public Task<List<Feriado>> ListarRangoAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
        => Task.FromResult(Feriados.Where(f => f.Fecha >= desde && f.Fecha <= hasta).OrderBy(f => f.Fecha).ToList());

    public Task<List<DiaNoLaborable>> ListarPropiosAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
        => Task.FromResult(Propios.Where(d => d.Fecha >= desde && d.Fecha <= hasta).OrderBy(d => d.Fecha).ToList());

    public Task<List<DateOnly>> FechasPropiasDeCuentaAsync(int tenantId, DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
        => Task.FromResult(Propios.Where(d => d.Fecha >= desde && d.Fecha <= hasta).Select(d => d.Fecha).ToList());

    public Task<DiaNoLaborable?> GetPropioAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(Propios.FirstOrDefault(d => d.Id == id));

    public Task<bool> ExistePropioAsync(DateOnly fecha, CancellationToken cancellationToken = default)
        => Task.FromResult(Propios.Any(d => d.Fecha == fecha));

    public void AgregarPropio(DiaNoLaborable dia) { dia.Id = Propios.Count + 1; Propios.Add(dia); }
    public void QuitarPropio(DiaNoLaborable dia) => Propios.Remove(dia);
}
