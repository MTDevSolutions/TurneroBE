using Shared.DTOs.Equipo;

namespace Application.Interfaces;

/// <summary>El equipo de la cuenta: la profesional suma a su secretaria y la administra (TUR-3). Solo rol admin.</summary>
public interface IEquipoService
{
    Task<List<MiembroEquipoDto>> ListarAsync(CancellationToken cancellationToken = default);
    Task<SumarMiembroResultadoDto> SumarAsync(SumarMiembroDto dto, CancellationToken cancellationToken = default);
    Task<MiembroEquipoDto> EditarAsync(int id, EditarMiembroDto dto, CancellationToken cancellationToken = default);
    Task<MiembroEquipoDto> DesactivarAsync(int id, CancellationToken cancellationToken = default);
    Task<MiembroEquipoDto> ReactivarAsync(int id, CancellationToken cancellationToken = default);
    Task<ClaveTemporalDto> ResetearClaveAsync(int id, CancellationToken cancellationToken = default);
    Task CancelarInvitacionAsync(int id, CancellationToken cancellationToken = default);
}
