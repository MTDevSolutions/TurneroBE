using Domain.Entities;

namespace Application.Interfaces;

public interface ISerieTurnoRepository
{
    void Agregar(SerieTurno serie);

    /// <summary>Serie de la cuenta (trackeada, con paciente y consultorio); null si no existe.</summary>
    Task<SerieTurno?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Series activas de TODAS las cuentas cuya próxima repetición cae antes de <paramref name="limiteUtc"/>.
    /// Trackeadas, con paciente y consultorio. Las usa el worker que corre la ventana de las series sin fin.
    /// </summary>
    Task<List<SerieTurno>> ListarParaExtenderAsync(DateTime limiteUtc, int maximo, CancellationToken cancellationToken = default);
}
