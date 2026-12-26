using Application.Exceptions;
using Application.Services;
using Shared.Constantes;
using Shared.DTOs.Perfil;
using Tests.Fakes;

namespace Tests.Services;

/// <summary>Mi perfil (TUR-5): cada persona edita lo suyo, y el titular con avisos no se queda sin celular.</summary>
public class PerfilServiceTests
{
    private readonly UsuarioRepositoryFake _usuarios = new(1);
    private readonly UnitOfWorkFake _uow = new();

    private PerfilService Servicio(int yo) => new(_usuarios, new SecurityContextServiceFake(yo), _uow);

    [Fact]
    public async Task La_secretaria_edita_su_nombre_celular_y_avisos()
    {
        var sole = _usuarios.AgregarCuenta(5, 1, rol: CteRoles.Secretaria);

        var p = await Servicio(sole.Id).EditarAsync(new PerfilEditarDto { Nombre = " Soledad Pérez ", Celular = "11 2345-6789", RecibeAvisos = false });

        Assert.Equal("Soledad Pérez", sole.Acceso.Nombre);
        Assert.Equal("5491123456789", sole.Celular);
        Assert.False(sole.RecibeAvisosWhatsapp);
        Assert.Equal(CteRoles.Secretaria, p.Rol);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task El_titular_con_avisos_necesita_celular_pero_sin_avisos_no()
    {
        var titular = _usuarios.AgregarCuenta(1, 1);
        titular.Celular = "5491199998888";

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Servicio(titular.Id).EditarAsync(new PerfilEditarDto { Nombre = "Lic", Celular = "", RecibeAvisos = true }));
        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("5491199998888", titular.Celular);

        await Servicio(titular.Id).EditarAsync(new PerfilEditarDto { Nombre = "Lic", Celular = "", RecibeAvisos = false });
        Assert.Null(titular.Celular);
    }

    [Fact]
    public async Task Sin_nombre_o_con_celular_invalido_da_400()
    {
        var sole = _usuarios.AgregarCuenta(5, 1, rol: CteRoles.Secretaria);

        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() =>
            Servicio(sole.Id).EditarAsync(new PerfilEditarDto { Nombre = " ", RecibeAvisos = true }))).StatusCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() =>
            Servicio(sole.Id).EditarAsync(new PerfilEditarDto { Nombre = "Sole", Celular = "123", RecibeAvisos = true }))).StatusCode);
        Assert.Equal(0, _uow.Guardados);
    }

    [Fact]
    public async Task Solo_ve_su_usuario_de_la_cuenta_actual()
    {
        var deOtraCuenta = _usuarios.AgregarCuenta(5, 2, rol: CteRoles.Secretaria);

        await Assert.ThrowsAsync<AppException>(() => Servicio(deOtraCuenta.Id).ObtenerAsync());
    }
}
