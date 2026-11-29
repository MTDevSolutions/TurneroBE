using Application.Interfaces;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

public class SerieTurnoRepository(TurneroContext context) : ISerieTurnoRepository
{
    public void Agregar(SerieTurno serie)
        => context.SeriesTurno.Add(serie); // TenantId lo completa SaveChanges

    public async Task<SerieTurno?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => await context.SeriesTurno
            .Include(s => s.Paciente)
            .Include(s => s.Sucursal)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

    // Todas las cuentas (sin query filter): el worker no tiene cuenta en contexto.
    public async Task<List<SerieTurno>> ListarParaExtenderAsync(DateTime limiteUtc, int maximo, CancellationToken cancellationToken = default)
        => await context.SeriesTurno.IgnoreQueryFilters()
            .Include(s => s.Paciente)
            .Include(s => s.Sucursal)
            .Where(s => s.Activa && s.ProximoInicio != null && s.ProximoInicio < limiteUtc)
            .OrderBy(s => s.ProximoInicio)
            .Take(maximo)
            .ToListAsync(cancellationToken);
}
