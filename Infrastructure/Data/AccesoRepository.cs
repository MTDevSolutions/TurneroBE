using Application.Interfaces;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

// Plataforma: Acceso no tiene filtro de tenant (el login todavía no sabe con qué cuenta va a trabajar).
public class AccesoRepository(TurneroContext context) : IAccesoRepository
{
    public async Task<Acceso?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
        => await context.Accesos.FirstOrDefaultAsync(a => a.Email == email, cancellationToken); // ya viene en minúsculas

    public async Task<Acceso?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => await context.Accesos.FirstOrDefaultAsync(a => a.Id == id, cancellationToken);

    public async Task<bool> EmailEnUsoAsync(string email, int? excluirId = null, CancellationToken cancellationToken = default)
        => await context.Accesos.AnyAsync(a => a.Email == email && a.Id != excluirId, cancellationToken);

    public void Agregar(Acceso acceso) => context.Accesos.Add(acceso);
}
