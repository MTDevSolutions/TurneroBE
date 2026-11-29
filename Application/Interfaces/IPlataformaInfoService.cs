using Shared.DTOs.Plataforma;

namespace Application.Interfaces;

/// <summary>Describe el producto para la consola de superadmin (ver PlataformaInfoDto).</summary>
public interface IPlataformaInfoService
{
    PlataformaInfoDto Obtener();
}
