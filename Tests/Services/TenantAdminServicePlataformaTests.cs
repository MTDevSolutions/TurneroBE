using Application.Exceptions;
using Application.Services;
using Domain.Entities;
using Shared.Constantes;
using Shared.DTOs.Plataforma;
using Tests.Fakes;

namespace Tests.Services;

/// <summary>
/// Contrato de plataforma que usa la consola de superadmin: vencimiento, gracia, suspensión con
/// motivo, reactivación al cobrar, edición, detalle y reseteo de clave.
/// </summary>
public class TenantAdminServicePlataformaTests
{
    private static readonly DateTime Hoy = new(2026, 12, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly TenantRepositoryFake _repo = new();
    private readonly TenantEstadoServiceFake _estado = new();
    private readonly UnitOfWorkFake _uow = new();
    private readonly RelojFake _reloj = new(new DateTimeOffset(Hoy));

    private TenantAdminService Servicio() => new(
        _repo, new PasswordServiceFake(), new SecurityContextServiceFake(id: 99), _estado, new WhatsappGatewayFake(), _uow, _reloj);

    private static DateTime Dia(int anio, int mes, int dia) => new(anio, mes, dia, 0, 0, 0, DateTimeKind.Utc);

    private Tenant Cuenta(int id = 5, string estado = CteEstadosTenant.Activo, DateTime? vence = null, DateTime? gracia = null)
        => _repo.Agregar(new Tenant
        {
            Id = id, Nombre = $"Cuenta {id}", Especialidad = CteEspecialidades.Otra, Estado = estado,
            FechaProximoPago = vence, FechaFinGracia = gracia
        });

    private static RegistrarPagoDto Pago(DateTime desde, DateTime hasta) => new() { Monto = 14900m, PeriodoDesde = desde, PeriodoHasta = hasta };

    // --- Cobro y vencimiento ---

    [Fact]
    public async Task Cobrar_corre_el_vencimiento_al_dia_siguiente_del_periodo_y_suma_la_gracia()
    {
        var t = Cuenta(vence: Dia(2026, 12, 1), gracia: Dia(2026, 12, 8));

        await Servicio().RegistrarPagoAsync(5, Pago(Dia(2026, 12, 1), Dia(2026, 12, 31)));

        Assert.Equal(Dia(2027, 1, 1), t.FechaProximoPago);
        Assert.Equal(Dia(2027, 1, 1).AddDays(CtePlataforma.DiasGracia), t.FechaFinGracia);
    }

    [Fact]
    public async Task Un_cobro_de_un_periodo_viejo_no_atrasa_el_vencimiento()
    {
        var t = Cuenta(vence: Dia(2027, 2, 1), gracia: Dia(2027, 2, 8));

        await Servicio().RegistrarPagoAsync(5, Pago(Dia(2026, 11, 1), Dia(2026, 11, 30)));

        Assert.Equal(Dia(2027, 2, 1), t.FechaProximoPago);
        Assert.Single(_repo.Pagos);
    }

    [Fact]
    public async Task Cobrar_reactiva_una_cuenta_suspendida_por_falta_de_pago()
    {
        var t = Cuenta(estado: CteEstadosTenant.Suspendido, vence: Dia(2026, 12, 1), gracia: Dia(2026, 12, 8));
        t.SuspensionAutomatica = true;
        t.MotivoSuspension = CtePlataforma.MotivoFaltaDePago;

        await Servicio().RegistrarPagoAsync(5, Pago(Dia(2026, 12, 1), Dia(2026, 12, 31)));

        Assert.Equal(CteEstadosTenant.Activo, t.Estado);
        Assert.Null(t.MotivoSuspension);
        Assert.False(t.SuspensionAutomatica);
        Assert.Contains(5, _estado.Invalidados);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Cobrar_no_levanta_una_suspension_hecha_a_mano()
    {
        var t = Cuenta(estado: CteEstadosTenant.Suspendido);
        t.MotivoSuspension = "Pidió la baja";

        await Servicio().RegistrarPagoAsync(5, Pago(Dia(2026, 12, 1), Dia(2026, 12, 31)));

        Assert.Equal(CteEstadosTenant.Suspendido, t.Estado);
        Assert.Equal("Pidió la baja", t.MotivoSuspension);
    }

    [Fact]
    public async Task Cobrar_un_periodo_que_no_cubre_hoy_no_reactiva()
    {
        // Debe noviembre y diciembre; paga solo noviembre: la gracia nueva ya venció.
        var t = Cuenta(estado: CteEstadosTenant.Suspendido, vence: Dia(2026, 11, 1), gracia: Dia(2026, 11, 8));
        t.SuspensionAutomatica = true;

        await Servicio().RegistrarPagoAsync(5, Pago(Dia(2026, 11, 1), Dia(2026, 11, 30)));

        Assert.Equal(CteEstadosTenant.Suspendido, t.Estado);
        Assert.Equal(Dia(2026, 12, 1), t.FechaProximoPago);
    }

    // --- Suspender / reactivar ---

    [Fact]
    public async Task Suspender_guarda_motivo_y_fecha_como_suspension_manual()
    {
        var t = Cuenta();

        await Servicio().SuspenderAsync(5, "  No contesta  ");

        Assert.Equal(CteEstadosTenant.Suspendido, t.Estado);
        Assert.Equal("No contesta", t.MotivoSuspension);
        Assert.Equal(Hoy, t.SuspendidoEn);
        Assert.False(t.SuspensionAutomatica);
        Assert.Contains(5, _estado.Invalidados);
    }

    [Fact]
    public async Task Reactivar_limpia_el_motivo()
    {
        var t = Cuenta(estado: CteEstadosTenant.Suspendido);
        t.MotivoSuspension = "x";
        t.SuspendidoEn = Hoy;

        await Servicio().ReactivarAsync(5);

        Assert.Equal(CteEstadosTenant.Activo, t.Estado);
        Assert.Null(t.MotivoSuspension);
        Assert.Null(t.SuspendidoEn);
    }

    [Fact]
    public async Task Reactivar_con_la_gracia_vencida_da_409_porque_el_worker_la_volveria_a_suspender()
    {
        var t = Cuenta(estado: CteEstadosTenant.Suspendido, vence: Dia(2026, 12, 1), gracia: Dia(2026, 12, 8));

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().ReactivarAsync(5));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(CteEstadosTenant.Suspendido, t.Estado);
        Assert.Equal(0, _uow.Guardados);
    }

    // --- Lista y situación de pago ---

    [Fact]
    public async Task Listar_calcula_la_situacion_de_pago_y_filtra_por_ella()
    {
        Cuenta(1);                                                       // sin fecha
        Cuenta(2, vence: Dia(2027, 1, 30), gracia: Dia(2027, 2, 6));    // al día
        Cuenta(3, vence: Dia(2026, 12, 18), gracia: Dia(2026, 12, 25)); // por vencer
        Cuenta(4, vence: Dia(2026, 12, 10), gracia: Dia(2026, 12, 17)); // en gracia
        Cuenta(6, vence: Dia(2026, 12, 1), gracia: Dia(2026, 12, 8));   // vencida

        var todas = await Servicio().ListarAsync();
        var porVencer = await Servicio().ListarAsync(new TenantFiltroDto { SituacionPago = CteSituacionPago.PorVencer });

        Assert.Equal(
            [CteSituacionPago.SinFecha, CteSituacionPago.AlDia, CteSituacionPago.PorVencer, CteSituacionPago.EnGracia, CteSituacionPago.Vencida],
            todas.OrderBy(t => t.Id).Select(t => t.SituacionPago));
        Assert.Equal(3, Assert.Single(porVencer).Id);
    }

    [Fact]
    public async Task Listar_filtra_por_estado_y_por_nombre()
    {
        Cuenta(1).Nombre = "Lic. Ana Pérez";
        Cuenta(2, estado: CteEstadosTenant.Suspendido).Nombre = "Fono Sur";

        var suspendidas = await Servicio().ListarAsync(new TenantFiltroDto { Estado = "suspendido" });
        var ana = await Servicio().ListarAsync(new TenantFiltroDto { Buscar = "ana" });

        Assert.Equal(2, Assert.Single(suspendidas).Id);
        Assert.Equal(1, Assert.Single(ana).Id);
    }

    // --- Edición ---

    [Fact]
    public async Task Editar_con_vencimiento_y_sin_gracia_la_calcula()
    {
        var t = Cuenta();

        var dto = await Servicio().EditarAsync(5, new TenantEditarDto
        {
            Nombre = " Nuevo ", Especialidad = "Psicologia", Plan = "Mensual", FechaProximoPago = new DateTime(2027, 1, 10)
        });

        Assert.Equal("Nuevo", t.Nombre);
        Assert.Equal(CteEspecialidades.Psicologia, t.Especialidad);
        Assert.Equal(CtePlanes.Mensual, t.Plan);
        Assert.Equal(Dia(2027, 1, 10), t.FechaProximoPago);
        Assert.Equal(Dia(2027, 1, 17), t.FechaFinGracia);
        Assert.Equal(CteSituacionPago.AlDia, dto.SituacionPago);
    }

    [Fact]
    public async Task Editar_sin_vencimiento_borra_la_gracia()
    {
        var t = Cuenta(vence: Dia(2026, 12, 1), gracia: Dia(2026, 12, 8));

        await Servicio().EditarAsync(5, new TenantEditarDto { Nombre = "X", Especialidad = "otra" });

        Assert.Null(t.FechaProximoPago);
        Assert.Null(t.FechaFinGracia);
    }

    [Theory]
    [InlineData("oro", null, null)]                 // plan desconocido
    [InlineData(null, null, "2027-01-10")]          // gracia sin vencimiento
    [InlineData(null, "2027-01-10", "2027-01-05")]  // gracia antes del vencimiento
    public async Task Editar_invalido_da_400_y_no_guarda(string? plan, string? vence, string? gracia)
    {
        Cuenta();

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().EditarAsync(5, new TenantEditarDto
        {
            Nombre = "X", Especialidad = "otra", Plan = plan,
            FechaProximoPago = vence is null ? null : DateTime.Parse(vence),
            FechaFinGracia = gracia is null ? null : DateTime.Parse(gracia)
        }));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal(0, _uow.Guardados);
    }

    // --- Detalle y clave ---

    [Fact]
    public async Task Detalle_trae_usuarios_cobros_y_datos_propios_del_producto()
    {
        Cuenta();
        Cuenta(6);
        _repo.Usuarios.Add(new Usuario { Id = 1, TenantId = 5, Rol = CteRoles.Admin, Acceso = new Acceso { Nombre = "Ana", Email = "ana@x.com", PasswordHash = "h" } });
        _repo.Usuarios.Add(new Usuario { Id = 2, TenantId = 6, Rol = CteRoles.Admin, Acceso = new Acceso { Nombre = "Otra", Email = "otra@x.com", PasswordHash = "h" } });
        _repo.AgregarPago(new PagoSuscripcion { Id = 1, TenantId = 5, PeriodoHasta = Dia(2026, 11, 30) });
        _repo.AgregarPago(new PagoSuscripcion { Id = 2, TenantId = 5, PeriodoHasta = Dia(2026, 12, 31) });

        var detalle = await Servicio().ObtenerAsync(5);

        Assert.Equal("ana@x.com", Assert.Single(detalle.Usuarios).Email);
        Assert.Equal([2, 1], detalle.Pagos.Select(p => p.Id));
        Assert.Contains(detalle.Extras, e => e.Etiqueta == "Términos de uso" && e.Valor == "Sin aceptar");
    }

    [Fact]
    public async Task Resetear_clave_cambia_el_hash_del_usuario_de_esa_cuenta()
    {
        var ana = new Usuario { Id = 1, TenantId = 5, Rol = CteRoles.Admin, Acceso = new Acceso { Nombre = "Ana", Email = "a@x.com", PasswordHash = "viejo" } };
        _repo.Usuarios.Add(ana);

        await Servicio().ResetearClaveAsync(5, 1, "NuevaClave1");

        Assert.Equal(PasswordServiceFake.Hash("NuevaClave1"), ana.Acceso.PasswordHash);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Resetear_clave_de_un_usuario_de_otra_cuenta_da_404()
    {
        _repo.Usuarios.Add(new Usuario { Id = 1, TenantId = 6, Rol = CteRoles.Admin, Acceso = new Acceso { Nombre = "Otra", Email = "o@x.com", PasswordHash = "h" } });

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().ResetearClaveAsync(5, 1, "NuevaClave1"));

        Assert.Equal(404, ex.StatusCode);
    }

    // --- Email de un usuario ---

    [Fact]
    public async Task Cambiar_email_guarda_el_nuevo_y_lo_devuelve()
    {
        var ana = new Usuario { Id = 1, TenantId = 5, Rol = CteRoles.Admin, Acceso = new Acceso { Nombre = "Ana", Email = "vieja@x.com", PasswordHash = "h" } };
        _repo.Usuarios.Add(ana);

        var dto = await Servicio().CambiarEmailUsuarioAsync(5, 1, "  Nueva@X.com ");

        Assert.Equal("nueva@x.com", ana.Acceso.Email);
        Assert.Equal("nueva@x.com", dto.Email);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Cambiar_email_a_uno_en_uso_da_409_y_no_guarda()
    {
        _repo.Usuarios.Add(new Usuario { Id = 1, TenantId = 5, Rol = CteRoles.Admin, Acceso = new Acceso { Nombre = "Ana", Email = "vieja@x.com", PasswordHash = "h" } });
        _repo.EmailsEnUso.Add("nueva@x.com");

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CambiarEmailUsuarioAsync(5, 1, "  Nueva@X.com "));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(0, _uow.Guardados);
    }

    [Fact]
    public async Task Cambiar_email_de_un_usuario_de_otro_tenant_da_404()
    {
        _repo.Usuarios.Add(new Usuario { Id = 1, TenantId = 6, Rol = CteRoles.Admin, Acceso = new Acceso { Nombre = "Otra", Email = "otra@x.com", PasswordHash = "h" } });

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CambiarEmailUsuarioAsync(5, 1, "nueva@x.com"));

        Assert.Equal(404, ex.StatusCode);
    }
}
