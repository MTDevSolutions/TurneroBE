using Application.Interfaces;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

public class FeriadoRepository(TurneroContext context) : IFeriadoRepository
{
    public async Task<List<Feriado>> ListarAnioAsync(int anio, CancellationToken cancellationToken = default)
    {
        var desde = new DateOnly(anio, 1, 1);
        var hasta = new DateOnly(anio, 12, 31);
        return await context.Feriados.Where(f => f.Fecha >= desde && f.Fecha <= hasta).ToListAsync(cancellationToken);
    }

    public void Agregar(Feriado feriado) => context.Feriados.Add(feriado);
    public void Quitar(Feriado feriado) => context.Feriados.Remove(feriado);

    public async Task<List<Feriado>> ListarRangoAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
        => await context.Feriados.AsNoTracking()
            .Where(f => f.Fecha >= desde && f.Fecha <= hasta)
            .OrderBy(f => f.Fecha)
            .ToListAsync(cancellationToken);

    public async Task<List<DiaNoLaborable>> ListarPropiosAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
        => await context.DiasNoLaborables.AsNoTracking()
            .Where(d => d.Fecha >= desde && d.Fecha <= hasta)
            .OrderBy(d => d.Fecha)
            .ToListAsync(cancellationToken);

    // Sin query filter: el worker de turnos fijos no tiene cuenta en contexto.
    public async Task<List<DateOnly>> FechasPropiasDeCuentaAsync(int tenantId, DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
        => await context.DiasNoLaborables.IgnoreQueryFilters()
            .Where(d => d.TenantId == tenantId && d.Fecha >= desde && d.Fecha <= hasta)
            .Select(d => d.Fecha)
            .ToListAsync(cancellationToken);

    public async Task<DiaNoLaborable?> GetPropioAsync(int id, CancellationToken cancellationToken = default)
        => await context.DiasNoLaborables.FirstOrDefaultAsync(d => d.Id == id, cancellationToken);

    public async Task<bool> ExistePropioAsync(DateOnly fecha, CancellationToken cancellationToken = default)
        => await context.DiasNoLaborables.AnyAsync(d => d.Fecha == fecha, cancellationToken);

    public void AgregarPropio(DiaNoLaborable dia) => context.DiasNoLaborables.Add(dia); // TenantId lo completa SaveChanges
    public void QuitarPropio(DiaNoLaborable dia) => context.DiasNoLaborables.Remove(dia);
}
