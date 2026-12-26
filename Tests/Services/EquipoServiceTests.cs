using Application.Exceptions;
using Application.Services;
using Domain.Entities;
using Shared.Constantes;
using Shared.DTOs.Equipo;
using Tests.Fakes;

namespace Tests.Services;

/// <summary>
/// El equipo de la cuenta (TUR-3). Lo que se protege: que un email nuevo reciba una clave temporal que hay que
/// cambiar, que uno existente quede como invitación sin tocar a la persona, y sobre todo que el titular no
/// pueda ponerle una clave a alguien que trabaja en otra cuenta (entraría como esa persona a la agenda ajena).
/// </summary>
public class EquipoServiceTests
{
    private const int Cuenta = 1;
    private const int TitularId = 1;

    private readonly UsuarioRepositoryFake _usuarios = new(Cuenta);
    private readonly AccesoRepositoryFake _accesos = new();
    private readonly SucursalRepositoryFake _sucursales = new();
    private readonly PasswordServiceFake _passwords = new();
    private readonly UsuarioEstadoServiceFake _estado = new();
    private readonly UnitOfWorkFake _uow = new();

    public EquipoServiceTests()
    {
        _sucursales.Agregar("Consultorio");
        var titular = _accesos.Agregar("lic@x.com", PasswordServiceFake.Hash("clave"), "Lic. Gomez");
        _usuarios.AgregarCuenta(titular.Id, Cuenta, usuarioId: TitularId, acceso: titular);
    }

    private EquipoService Servicio(string rol = CteRoles.Admin) => new(_usuarios, _accesos, _sucursales, _passwords, _estado,
        new TenantContextFake(Cuenta, rol: rol), new SecurityContextServiceFake(TitularId), _uow,
        new RelojFake(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero)));

    private static SumarMiembroDto Dto(string email = "sole@x.com", string? celular = null)
        => new() { Nombre = "Sole", Email = email, Celular = celular };

    private Usuario Secretaria(int tenantId = Cuenta, bool aceptada = true, bool activa = true, Acceso? acceso = null)
    {
        acceso ??= _accesos.Agregar($"s{_accesos.Accesos.Count}@x.com", PasswordServiceFake.Hash("vieja"), "Sole");
        return _usuarios.AgregarCuenta(acceso.Id, tenantId, rol: CteRoles.Secretaria, aceptada: aceptada, activo: activa, acceso: acceso);
    }

    // ---------- Sumar ----------

    [Fact]
    public async Task Un_email_nuevo_crea_la_persona_con_clave_temporal_que_tiene_que_cambiar()
    {
        var r = await Servicio().SumarAsync(Dto(" SOLE@x.com ", celular: "11 2345-6789"));

        Assert.False(r.Invitacion);
        Assert.Equal(CteEquipo.LargoClaveTemporal, r.ClaveTemporal!.Length);
        var acceso = _accesos.Accesos.Single(a => a.Email == "sole@x.com");
        Assert.True(acceso.DebeCambiarClave);
        Assert.Equal(PasswordServiceFake.Hash(r.ClaveTemporal), acceso.PasswordHash);

        var usuario = _usuarios.Usuarios.Single(u => u.AccesoId == acceso.Id);
        Assert.Equal(CteRoles.Secretaria, usuario.Rol);
        Assert.Equal(Cuenta, usuario.TenantId);
        Assert.NotNull(usuario.AceptadoEn);
        Assert.Equal("5491123456789", usuario.Celular);
        Assert.Equal(CteEquipo.Activa, r.Miembro.Estado);
        Assert.True(r.Miembro.RecibeAvisos); // TUR-5: por defecto sí
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Un_email_existente_queda_como_invitacion_sin_tocar_a_la_persona()
    {
        var otra = _accesos.Agregar("sole@x.com", PasswordServiceFake.Hash("suya"), "Soledad Perez");
        _usuarios.AgregarCuenta(otra.Id, tenantId: 2, rol: CteRoles.Secretaria, acceso: otra);

        var r = await Servicio().SumarAsync(Dto("sole@x.com"));

        Assert.True(r.Invitacion);
        Assert.Null(r.ClaveTemporal);
        Assert.Equal(CteEquipo.Invitacion, r.Miembro.Estado);
        Assert.Equal("Soledad Perez", r.Miembro.Nombre); // el nombre del alta no pisa el de la persona
        Assert.Equal(PasswordServiceFake.Hash("suya"), otra.PasswordHash);
        Assert.False(otra.DebeCambiarClave);
        Assert.Null(_usuarios.Usuarios.Single(u => u.TenantId == Cuenta && u.AccesoId == otra.Id).AceptadoEn);
    }

    [Fact]
    public async Task Alguien_que_ya_esta_en_la_cuenta_da_409()
    {
        var sole = Secretaria();

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().SumarAsync(Dto(sole.Acceso.Email)));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(0, _uow.Guardados);
    }

    [Fact]
    public async Task Un_celular_invalido_da_400()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().SumarAsync(Dto(celular: "123")));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task La_secretaria_no_maneja_el_equipo()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio(CteRoles.Secretaria).SumarAsync(Dto()));
        Assert.Equal(403, ex.StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<AppException>(() => Servicio(CteRoles.Secretaria).ListarAsync())).StatusCode);
    }

    // ---------- Listar ----------

    [Fact]
    public async Task Lista_el_titular_primero_y_dice_a_quien_se_le_puede_resetear_la_clave()
    {
        var soloAca = Secretaria();
        var conOtraCuenta = Secretaria();
        _usuarios.AgregarCuenta(conOtraCuenta.AccesoId, tenantId: 2, aceptada: false, acceso: conOtraCuenta.Acceso); // invitada en otra
        var invitada = Secretaria(aceptada: false);

        var lista = await Servicio().ListarAsync();

        Assert.Equal(4, lista.Count);
        Assert.Equal(CteRoles.Admin, lista[0].Rol);
        Assert.True(lista[0].EsYo);
        Assert.False(lista[0].PuedeResetearClave);
        Assert.True(lista.Single(m => m.Id == soloAca.Id).PuedeResetearClave);
        Assert.False(lista.Single(m => m.Id == conOtraCuenta.Id).PuedeResetearClave);
        Assert.True(lista.Single(m => m.Id == conOtraCuenta.Id).TieneOtrasCuentas);
        Assert.Equal(CteEquipo.Invitacion, lista.Single(m => m.Id == invitada.Id).Estado);
        Assert.DoesNotContain(lista, m => m.Id == _usuarios.Usuarios.Single(u => u.TenantId == 2).Id); // la de otra cuenta no
    }

    // ---------- Clave ----------

    [Fact]
    public async Task Resetea_la_clave_de_una_secretaria_que_solo_trabaja_aca()
    {
        var sole = Secretaria();

        var r = await Servicio().ResetearClaveAsync(sole.Id);

        Assert.Equal(PasswordServiceFake.Hash(r.ClaveTemporal), sole.Acceso.PasswordHash);
        Assert.True(sole.Acceso.DebeCambiarClave);
        Assert.Equal(1, _uow.Guardados);
    }

    [Theory]
    [InlineData(true, true)]    // activa en otra cuenta
    [InlineData(false, true)]   // desactivada en otra cuenta
    [InlineData(true, false)]   // invitada en otra cuenta
    public async Task No_resetea_la_clave_de_alguien_con_otra_cuenta(bool activaEnLaOtra, bool aceptadaEnLaOtra)
    {
        var sole = Secretaria();
        _usuarios.AgregarCuenta(sole.AccesoId, tenantId: 2, activo: activaEnLaOtra, aceptada: aceptadaEnLaOtra,
            rol: CteRoles.Secretaria, acceso: sole.Acceso);

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().ResetearClaveAsync(sole.Id));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(PasswordServiceFake.Hash("vieja"), sole.Acceso.PasswordHash);
        Assert.Equal(0, _uow.Guardados);
    }

    [Fact]
    public async Task No_resetea_la_propia_ni_la_de_alguien_de_otra_cuenta()
    {
        var ajena = Secretaria(tenantId: 2);

        Assert.Equal(400, (await Assert.ThrowsAsync<AppException>(() => Servicio().ResetearClaveAsync(TitularId))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => Servicio().ResetearClaveAsync(ajena.Id))).StatusCode);
    }

    // ---------- Desactivar, reactivar, cancelar ----------

    [Fact]
    public async Task Desactivar_y_reactivar_limpian_el_cache_para_que_valga_enseguida()
    {
        var sole = Secretaria();

        var desactivada = await Servicio().DesactivarAsync(sole.Id);
        Assert.False(sole.Activo);
        Assert.Equal(CteEquipo.Desactivada, desactivada.Estado);

        await Servicio().ReactivarAsync(sole.Id);
        Assert.True(sole.Activo);
        Assert.Equal([sole.Id, sole.Id], _estado.Invalidados);
    }

    [Fact]
    public async Task No_se_desactiva_al_titular()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().DesactivarAsync(TitularId));
        Assert.Equal(400, ex.StatusCode);
        Assert.True(_usuarios.Usuarios.Single(u => u.Id == TitularId).Activo);
    }

    [Fact]
    public async Task Cancelar_una_invitacion_la_borra_pero_a_quien_ya_acepto_no()
    {
        var invitada = Secretaria(aceptada: false);
        var activa = Secretaria();

        await Servicio().CancelarInvitacionAsync(invitada.Id);
        Assert.DoesNotContain(invitada, _usuarios.Usuarios);

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CancelarInvitacionAsync(activa.Id));
        Assert.Equal(409, ex.StatusCode);
        Assert.Contains(activa, _usuarios.Usuarios);
    }

    [Fact]
    public async Task El_titular_que_recibe_avisos_no_se_queda_sin_celular()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().EditarAsync(TitularId, new EditarMiembroDto { Celular = " " }));
        Assert.Equal(400, ex.StatusCode);

        // Si le deja los avisos a la secretaria, sí puede.
        var sinAvisos = await Servicio().EditarAsync(TitularId, new EditarMiembroDto { Celular = null, RecibeAvisos = false });
        Assert.False(sinAvisos.RecibeAvisos);
        Assert.Null(sinAvisos.Celular);

        var sole = Secretaria();
        var editada = await Servicio().EditarAsync(sole.Id, new EditarMiembroDto { Celular = null });
        Assert.Null(editada.Celular);
    }
}
