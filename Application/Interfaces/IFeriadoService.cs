using Shared.DTOs.Feriado;

namespace Application.Interfaces;

public interface IFeriadoService
{
    Task<List<FeriadoDto>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default);
    Task<FeriadoDto> AgregarPropioAsync(DiaNoLaborableGuardarDto dto, CancellationToken cancellationToken = default);
    Task QuitarPropioAsync(int id, CancellationToken cancellationToken = default);
}
