using Shared.DTOs.Perfil;

namespace Application.Interfaces;

/// <summary>Mi perfil (TUR-5): cada persona edita su nombre, y su celular y avisos en la cuenta actual.</summary>
public interface IPerfilService
{
    Task<PerfilDto> ObtenerAsync(CancellationToken cancellationToken = default);
    Task<PerfilDto> EditarAsync(PerfilEditarDto dto, CancellationToken cancellationToken = default);
}
