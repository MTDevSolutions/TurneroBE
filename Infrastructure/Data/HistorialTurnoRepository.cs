using Application.Interfaces;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

// El global query filter limita todo al tenant del request.
public class HistorialTurnoRepository(TurneroContext context) : IHistorialTurnoRepository
{
    public async Task<List<HistorialTurno>> ListarPorTurnoAsync(int turnoId, CancellationToken cancellationToken = default)
        => await context.HistorialesTurno.AsNoTracking()
            .Include(h => h.Usuario).ThenInclude(u => u!.Acceso)
            .Where(h => h.TurnoId == turnoId)
            .OrderByDescending(h => h.Fecha)
            .ThenByDescending(h => h.Id)
            .ToListAsync(cancellationToken);

    // TenantId: lo completa SaveChanges si hay cuenta en contexto; si no (webhook, workers), lo trae la fila.
    public void Agregar(HistorialTurno fila) => context.HistorialesTurno.Add(fila);
}
