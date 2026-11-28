using Shared.DTOs.Turno;

namespace Application.Interfaces;

/// <summary>Turnos fijos: alta, cambio de horario "desde este turno" y baja "desde este turno".</summary>
public interface ISerieTurnoService
{
    Task<SerieTurnoResultadoDto> CrearAsync(SerieTurnoCrearDto dto, CancellationToken cancellationToken = default);
    Task<SerieTurnoResultadoDto> EditarDesdeAsync(int turnoId, SerieTurnoEditarDto dto, CancellationToken cancellationToken = default);
    Task<SerieTurnoResultadoDto> TerminarDesdeAsync(int turnoId, SerieTurnoTerminarDto dto, CancellationToken cancellationToken = default);
}
