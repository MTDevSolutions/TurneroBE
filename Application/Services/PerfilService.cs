using Application.Exceptions;
using Application.Helpers;
using Application.Interfaces;
using Application.UseCases.Security_Context;
using Domain.Entities;
using Shared.DTOs.Perfil;

namespace Application.Services;

/// <summary>
/// Mi perfil (TUR-5). Lo usa cualquiera con token de cuenta (titular o secretaria) sobre sí mismo: el usuario
/// sale del token, nunca del request. El nombre es del Acceso (vale para todas sus cuentas y es el que se ve
/// en el historial de turnos); celular y "recibe avisos" son de esta cuenta.
/// </summary>
public class PerfilService(
    IUsuarioRepository usuarios,
    ISecurityContextService currentUser,
    IUnitOfWork uow) : IPerfilService
{
    public async Task<PerfilDto> ObtenerAsync(CancellationToken cancellationToken = default)
        => Mapear(await YoAsync(cancellationToken));

    public async Task<PerfilDto> EditarAsync(PerfilEditarDto dto, CancellationToken cancellationToken = default)
    {
        var yo = await YoAsync(cancellationToken);
        var nombre = dto.Nombre?.Trim();
        if (string.IsNullOrEmpty(nombre))
            throw AppException.Validacion("Ingresá tu nombre.");

        AvisosUsuario.Aplicar(yo, dto.Celular, dto.RecibeAvisos);
        yo.Acceso.Nombre = nombre;
        await uow.GuardarAsync(cancellationToken);
        return Mapear(yo);
    }

    private async Task<Usuario> YoAsync(CancellationToken cancellationToken)
        => await usuarios.GetConAccesoAsync(currentUser.Id, cancellationToken) ?? throw AppException.RegistroNoExiste();

    private static PerfilDto Mapear(Usuario u) => new()
    {
        Nombre = u.Acceso.Nombre,
        Email = u.Acceso.Email,
        Rol = u.Rol,
        Celular = u.Celular,
        RecibeAvisos = u.RecibeAvisosWhatsapp,
    };
}
