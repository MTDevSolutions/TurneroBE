using Application.Interfaces;

namespace Tests.Fakes;

public class UsuarioEstadoServiceFake(bool habilitado = true) : IUsuarioEstadoService
{
    public List<int> Invalidados { get; } = [];
    public bool Habilitado { get; set; } = habilitado;

    public Task<bool> EstaHabilitadoAsync(int usuarioId, CancellationToken cancellationToken = default)
        => Task.FromResult(Habilitado);

    public void InvalidarCache(int usuarioId) => Invalidados.Add(usuarioId);
}
