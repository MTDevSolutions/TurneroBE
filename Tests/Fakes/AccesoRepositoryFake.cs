using Application.Interfaces;
using Domain.Entities;

namespace Tests.Fakes;

/// <summary>Fake in-memory de IAccesoRepository (personas que entran, TUR-2).</summary>
public class AccesoRepositoryFake : IAccesoRepository
{
    public List<Acceso> Accesos { get; } = [];

    public Acceso Agregar(string email, string passwordHash, string nombre = "Persona", bool activo = true)
    {
        var a = new Acceso { Id = Accesos.Count + 1, Email = email, PasswordHash = passwordHash, Nombre = nombre, Activo = activo };
        Accesos.Add(a);
        return a;
    }

    public Task<Acceso?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
        => Task.FromResult(Accesos.FirstOrDefault(a => a.Email == email));

    public Task<Acceso?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
        => Task.FromResult(Accesos.FirstOrDefault(a => a.Id == id));

    public Task<bool> EmailEnUsoAsync(string email, int? excluirId = null, CancellationToken cancellationToken = default)
        => Task.FromResult(Accesos.Any(a => a.Email == email && a.Id != excluirId));

    public void Agregar(Acceso acceso)
    {
        acceso.Id = Accesos.Count + 1;
        Accesos.Add(acceso);
    }
}
