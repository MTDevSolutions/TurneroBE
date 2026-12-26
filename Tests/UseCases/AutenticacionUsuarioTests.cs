using Application.Exceptions;
using Application.UseCases.Auth;
using Domain.Entities;
using Tests.Fakes;

namespace Tests.UseCases;

/// <summary>
/// Login de las personas que trabajan en una o varias cuentas (TUR-2). Lo que se protege:
/// que sin la password correcta un email existente y uno inexistente sean indistinguibles; que con una
/// sola cuenta se entre como antes; que con varias se elija, sin poder elegir una ajena, suspendida,
/// desactivada o con la invitación pendiente.
/// </summary>
public class AutenticacionUsuarioTests
{
    private const string Email = "juan@consultorio.com";
    private const string Password = "Secreta123!";

    private readonly AccesoRepositoryFake _accesos = new();
    private readonly UsuarioRepositoryFake _usuarios = new();
    private readonly PasswordServiceFake _passwords = new();
    private readonly UnitOfWorkFake _uow = new();

    private AutenticacionUsuario Caso() => new(_accesos, _usuarios, _passwords, _uow, new RelojFake(new DateTimeOffset(2026, 12, 26, 12, 0, 0, TimeSpan.Zero)));

    private Acceso Persona(bool activo = true) => _accesos.Agregar(Email, PasswordServiceFake.Hash(Password), "Juan", activo);

    // ---------- Login ----------

    [Fact]
    public async Task Con_una_sola_cuenta_entra_directo()
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7);

        var r = await Caso().LoginAsync("  JUAN@consultorio.com ", Password);

        Assert.Equal(juan.Id, r.Acceso.Id);
        Assert.Equal(7, r.Unica!.TenantId);
    }

    [Fact]
    public async Task Con_varias_cuentas_las_devuelve_para_elegir_con_las_suspendidas_al_final()
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7, nombre: "Lic. Zapata");
        _usuarios.AgregarCuenta(juan.Id, tenantId: 8, nombre: "Lic. Alvarez", estado: "suspendido");
        _usuarios.AgregarCuenta(juan.Id, tenantId: 9, nombre: "Lic. Benitez");

        var r = await Caso().LoginAsync(Email, Password);

        Assert.Null(r.Unica);
        Assert.Equal([9, 7, 8], r.Cuentas.Select(c => c.TenantId));
        Assert.True(r.Cuentas[^1].Suspendida);
    }

    [Fact]
    public async Task Las_cuentas_desactivadas_no_cuentan()
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7);
        _usuarios.AgregarCuenta(juan.Id, tenantId: 8, activo: false);

        var r = await Caso().LoginAsync(Email, Password);

        Assert.Equal(7, r.Unica!.TenantId); // entra directo: la otra no es elegible
    }

    // ---------- Invitaciones (TUR-3) ----------

    [Fact]
    public async Task Con_una_invitacion_pendiente_pasa_por_el_selector_aunque_tenga_una_sola_cuenta()
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7);
        _usuarios.AgregarCuenta(juan.Id, tenantId: 9, nombre: "Lic. Benitez", aceptada: false, rol: "secretaria");

        var r = await Caso().LoginAsync(Email, Password);

        Assert.Null(r.Unica);
        Assert.Equal([7], r.Cuentas.Select(c => c.TenantId));      // la invitada no se puede elegir
        Assert.Equal([9], r.Invitaciones.Select(c => c.TenantId));
    }

    [Fact]
    public async Task Solo_con_invitaciones_entra_igual_para_aceptarlas()
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 9, aceptada: false, rol: "secretaria");

        var r = await Caso().LoginAsync(Email, Password);

        Assert.Empty(r.Cuentas);
        Assert.Single(r.Invitaciones);
    }

    [Fact]
    public async Task Una_invitacion_de_alguien_desactivado_no_cuenta()
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 9, aceptada: false, activo: false);

        await Assert.ThrowsAsync<AppException>(() => Caso().LoginAsync(Email, Password));
    }

    [Fact]
    public async Task Aceptar_una_invitacion_la_vuelve_elegible()
    {
        var juan = Persona();
        var invitacion = _usuarios.AgregarCuenta(juan.Id, tenantId: 9, aceptada: false, rol: "secretaria");

        await Caso().AceptarInvitacionAsync(juan.Id, invitacion.Id);

        Assert.NotNull(invitacion.AceptadoEn);
        Assert.Equal(1, _uow.Guardados);
        var (_, cuenta) = await Caso().ElegirCuentaAsync(juan.Id, 9);
        Assert.Equal("secretaria", cuenta.Rol);
    }

    [Fact]
    public async Task Rechazar_una_invitacion_la_borra()
    {
        var juan = Persona();
        var invitacion = _usuarios.AgregarCuenta(juan.Id, tenantId: 9, aceptada: false);

        await Caso().RechazarInvitacionAsync(juan.Id, invitacion.Id);

        Assert.Empty(_usuarios.Usuarios);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task No_se_puede_aceptar_la_invitacion_de_otra_persona_ni_una_ya_aceptada()
    {
        var juan = Persona();
        var ana = _accesos.Agregar("ana@x.com", PasswordServiceFake.Hash("x"), "Ana");
        var deAna = _usuarios.AgregarCuenta(ana.Id, tenantId: 9, aceptada: false);
        var yaAceptada = _usuarios.AgregarCuenta(juan.Id, tenantId: 7);

        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => Caso().AceptarInvitacionAsync(juan.Id, deAna.Id))).StatusCode);
        Assert.Equal(404, (await Assert.ThrowsAsync<AppException>(() => Caso().RechazarInvitacionAsync(juan.Id, yaAceptada.Id))).StatusCode);
        Assert.Null(deAna.AceptadoEn);
        Assert.Equal(2, _usuarios.Usuarios.Count);
        Assert.Equal(0, _uow.Guardados);
    }

    [Fact]
    public async Task Email_inexistente_da_401_y_nivela_el_timing()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Caso().LoginAsync("nadie@x.com", Password));

        Assert.Equal(401, ex.StatusCode);
        Assert.True(_passwords.VerificarDummyLlamado, "sin VerificarDummy el email inexistente responde más rápido");
    }

    [Fact]
    public async Task Password_incorrecta_da_401_aunque_la_persona_este_desactivada()
    {
        // Sin la password correcta no se revela nada del estado: mismo 401 que un email inexistente.
        Persona(activo: false);

        var ex = await Assert.ThrowsAsync<AppException>(() => Caso().LoginAsync(Email, "otra"));

        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public async Task Persona_desactivada_da_403()
    {
        var juan = Persona(activo: false);
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7);

        var ex = await Assert.ThrowsAsync<AppException>(() => Caso().LoginAsync(Email, Password));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Sin_ninguna_cuenta_habilitada_da_403()
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7, activo: false);

        var ex = await Assert.ThrowsAsync<AppException>(() => Caso().LoginAsync(Email, Password));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Con_su_unica_cuenta_suspendida_da_403_como_siempre()
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7, estado: "suspendido");

        var ex = await Assert.ThrowsAsync<AppException>(() => Caso().LoginAsync(Email, Password));

        Assert.Equal(403, ex.StatusCode);
        Assert.Equal(AppException.TenantSuspendido().Message, ex.Message);
    }

    // ---------- Elegir / cambiar de cuenta ----------

    [Fact]
    public async Task Elegir_una_cuenta_propia_la_devuelve()
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7);
        _usuarios.AgregarCuenta(juan.Id, tenantId: 8, usuarioId: 42, rol: "secretaria");

        var (acceso, cuenta) = await Caso().ElegirCuentaAsync(juan.Id, 8);

        Assert.Equal(juan.Id, acceso.Id);
        Assert.Equal(42, cuenta.UsuarioId);
        Assert.Equal("secretaria", cuenta.Rol);
    }

    [Fact]
    public async Task No_se_puede_elegir_una_cuenta_ajena()
    {
        var juan = Persona();
        var otra = _accesos.Agregar("otra@x.com", "h");
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7);
        _usuarios.AgregarCuenta(otra.Id, tenantId: 99);

        var ex = await Assert.ThrowsAsync<AppException>(() => Caso().ElegirCuentaAsync(juan.Id, 99));

        Assert.Equal(403, ex.StatusCode);
    }

    [Theory]
    [InlineData("suspendido", true, true)]
    [InlineData("activo", false, true)]
    [InlineData("activo", true, false)]
    public async Task No_se_puede_elegir_una_cuenta_suspendida_desactivada_o_sin_aceptar(string estado, bool activo, bool aceptada)
    {
        var juan = Persona();
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7);
        _usuarios.AgregarCuenta(juan.Id, tenantId: 8, estado: estado, activo: activo, aceptada: aceptada);

        var ex = await Assert.ThrowsAsync<AppException>(() => Caso().ElegirCuentaAsync(juan.Id, 8));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Una_persona_desactivada_no_puede_cambiar_de_cuenta()
    {
        var juan = Persona(activo: false);
        _usuarios.AgregarCuenta(juan.Id, tenantId: 7);

        var ex = await Assert.ThrowsAsync<AppException>(() => Caso().ElegirCuentaAsync(juan.Id, 7));

        Assert.Equal(403, ex.StatusCode);
    }

    // ---------- Cambiar la propia clave ----------

    [Fact]
    public async Task Cambiar_clave_guarda_la_nueva_y_baja_el_pedido_de_cambio()
    {
        var juan = Persona();
        juan.DebeCambiarClave = true;

        await Caso().CambiarClaveAsync(juan.Id, Password, "OtraClave99");

        Assert.Equal(PasswordServiceFake.Hash("OtraClave99"), juan.PasswordHash);
        Assert.False(juan.DebeCambiarClave);
        Assert.Equal(1, _uow.Guardados);
    }

    [Theory]
    [InlineData("incorrecta", "OtraClave99")]
    [InlineData(Password, "corta")]
    [InlineData(Password, Password)]
    public async Task Cambiar_clave_con_datos_invalidos_da_400_y_no_guarda(string actual, string nueva)
    {
        var juan = Persona();

        var ex = await Assert.ThrowsAsync<AppException>(() => Caso().CambiarClaveAsync(juan.Id, actual, nueva));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(PasswordServiceFake.Hash(Password), juan.PasswordHash);
        Assert.Equal(0, _uow.Guardados);
    }
}
