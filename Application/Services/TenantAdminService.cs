using Application.Exceptions;
using Application.Helpers;
using Application.Interfaces;
using Application.Interfaces.Auth;
using Application.UseCases.Security_Context;
using Domain.Entities;
using Shared.Constantes;
using Shared.DTOs.Plataforma;

namespace Application.Services;

public class TenantAdminService(
    ITenantRepository repository,
    IPasswordService passwordService,
    ISecurityContextService currentUser,
    ITenantEstadoService tenantEstadoService,
    IWhatsappGateway gateway,
    IUnitOfWork uow,
    TimeProvider reloj) : ITenantAdminService
{
    public async Task<TenantDto> CrearAsync(TenantCrearDto dto, CancellationToken cancellationToken = default)
    {
        var especialidad = ValidarEspecialidad(dto.Especialidad);

        // El celular personal recibe los avisos de cancelación: uno mal cargado los manda a otra persona.
        var celular = TelefonoWhatsappHelper.Normalizar(dto.AdminCelular)
            ?? throw AppException.Validacion("El celular del profesional no es válido. Cargalo con código de área, sin 0 ni 15 (ej. 11 2345-6789).");

        var plan = ValidarPlan(dto.Plan);

        var email = dto.AdminEmail.Trim().ToLowerInvariant(); // el login busca en minúsculas
        if (await repository.EmailUsuarioEnUsoAsync(email, cancellationToken))
            throw AppException.Conflicto($"El email '{email}' ya está en uso.");

        var tenant = new Tenant
        {
            Nombre = dto.Nombre.Trim(),
            Especialidad = especialidad,
            Plan = plan,
            Estado = CteEstadosTenant.Activo,
            FechaAlta = Ahora()
        };

        var consultorio = new Sucursal
        {
            Nombre = dto.ConsultorioNombre.Trim(),
            Direccion = string.IsNullOrWhiteSpace(dto.ConsultorioDireccion) ? null : dto.ConsultorioDireccion.Trim(),
            Activa = true
        };

        // La persona (email y clave) y su lugar en esta cuenta (TUR-2). El alta con un email que ya existe
        // sigue dando 409; sumar a alguien que ya trabaja en otra cuenta es la invitación de TUR-3.
        var admin = new Usuario
        {
            Acceso = new Acceso
            {
                Nombre = dto.AdminNombre.Trim(),
                Email = email,
                PasswordHash = passwordService.Encriptar(dto.AdminPassword),
                Activo = true,
                FechaAlta = Ahora()
            },
            Rol = CteRoles.Admin,
            Celular = celular,
            Activo = true,
            AceptadoEn = Ahora()
        };

        await repository.CrearConAdminAsync(tenant, consultorio, admin, new Configuracion(), cancellationToken);
        return Mapear(tenant);
    }

    public async Task<List<TenantDto>> ListarAsync(TenantFiltroDto? filtro = null, CancellationToken cancellationToken = default)
    {
        var ahora = Ahora();
        var lista = (await repository.ListarAsync(cancellationToken)).Select(t => Mapear(t, ahora));

        // Pocas cuentas por producto: filtrar en memoria alcanza y deja la situación de pago en un solo lugar.
        if (!string.IsNullOrWhiteSpace(filtro?.Estado))
            lista = lista.Where(t => t.Estado == filtro.Estado.Trim().ToLowerInvariant());
        if (!string.IsNullOrWhiteSpace(filtro?.SituacionPago))
            lista = lista.Where(t => t.SituacionPago == filtro.SituacionPago.Trim().ToLowerInvariant());
        if (!string.IsNullOrWhiteSpace(filtro?.Buscar))
            lista = lista.Where(t => t.Nombre.Contains(filtro.Buscar.Trim(), StringComparison.OrdinalIgnoreCase));

        return lista.ToList();
    }

    public async Task<TenantDetalleDto> ObtenerAsync(int id, CancellationToken cancellationToken = default)
    {
        var tenant = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw AppException.RegistroNoExiste();
        return await DetalleAsync(tenant, cancellationToken);
    }

    public async Task<TenantDetalleDto> EditarAsync(int id, TenantEditarDto dto, CancellationToken cancellationToken = default)
    {
        var tenant = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw AppException.RegistroNoExiste();

        var especialidad = ValidarEspecialidad(dto.Especialidad);
        var plan = ValidarPlan(dto.Plan);

        DateTime? proximo = dto.FechaProximoPago is DateTime p ? VencimientoTenant.Dia(p) : null;
        DateTime? gracia = dto.FechaFinGracia is DateTime g ? VencimientoTenant.Dia(g) : null;

        if (gracia is not null && proximo is null)
            throw AppException.Validacion("Para cargar el fin de gracia hace falta el vencimiento.");
        if (gracia < proximo)
            throw AppException.Validacion("La gracia no puede terminar antes del vencimiento.");

        tenant.Nombre = dto.Nombre.Trim();
        tenant.Especialidad = especialidad;
        tenant.Plan = plan;
        tenant.FechaProximoPago = proximo;
        tenant.FechaFinGracia = proximo is DateTime vence ? gracia ?? VencimientoTenant.FinGracia(vence) : null;

        await uow.GuardarAsync(cancellationToken);
        return await DetalleAsync(tenant, cancellationToken);
    }

    public async Task SuspenderAsync(int id, string? motivo = null, CancellationToken cancellationToken = default)
    {
        var tenant = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw AppException.RegistroNoExiste();

        tenant.Estado = CteEstadosTenant.Suspendido;
        tenant.MotivoSuspension = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        tenant.SuspendidoEn = Ahora();
        tenant.SuspensionAutomatica = false; // a mano: solo se levanta a mano, aunque después pague

        await GuardarEstadoAsync(tenant, cancellationToken);
    }

    public async Task ReactivarAsync(int id, CancellationToken cancellationToken = default)
    {
        var tenant = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw AppException.RegistroNoExiste();

        // Con la gracia vencida, el worker la volvería a suspender en la próxima pasada.
        if (tenant.FechaFinGracia is DateTime gracia && gracia <= Ahora())
            throw AppException.Conflicto("La cuenta tiene la gracia vencida: registrá el cobro o corré el vencimiento antes de reactivarla.");

        Reactivar(tenant);
        await GuardarEstadoAsync(tenant, cancellationToken);
    }

    public async Task<List<PagoSuscripcionDto>> ListarPagosAsync(int id, CancellationToken cancellationToken = default)
    {
        _ = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw AppException.RegistroNoExiste();
        return (await repository.PagosAsync(id, cancellationToken)).Select(MapearPago).ToList();
    }

    public async Task<PagoSuscripcionDto> RegistrarPagoAsync(int id, RegistrarPagoDto dto, CancellationToken cancellationToken = default)
    {
        var tenant = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw AppException.RegistroNoExiste();

        var desde = VencimientoTenant.Dia(dto.PeriodoDesde);
        var hasta = VencimientoTenant.Dia(dto.PeriodoHasta);

        if (hasta < desde)
            throw AppException.Validacion("El período del pago termina antes de empezar.");

        var pago = new PagoSuscripcion
        {
            // El superadmin no tiene tenant en contexto, así que el stamp automático no aplica.
            TenantId = id,
            Monto = dto.Monto,
            PeriodoDesde = desde,
            PeriodoHasta = hasta,
            FechaRegistro = Ahora(),
            RegistradoPor = currentUser.Id
        };
        repository.AgregarPago(pago);

        // El cobro corre el vencimiento, pero uno de un período viejo (cargado tarde) no lo atrasa.
        var proximo = VencimientoTenant.ProximoPagoTrasCobro(hasta);
        if (tenant.FechaProximoPago is null || proximo > tenant.FechaProximoPago)
        {
            tenant.FechaProximoPago = proximo;
            tenant.FechaFinGracia = VencimientoTenant.FinGracia(proximo);
        }

        // Solo se levanta sola la suspensión que puso el sistema por falta de pago.
        var reactivada = tenant.Estado == CteEstadosTenant.Suspendido && tenant.SuspensionAutomatica
            && tenant.FechaFinGracia > Ahora();
        if (reactivada)
            Reactivar(tenant);

        await uow.GuardarAsync(cancellationToken);
        if (reactivada)
            tenantEstadoService.InvalidarCache(id);

        return MapearPago(pago);
    }

    public async Task ResetearClaveAsync(int id, int usuarioId, string nuevaPassword, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(nuevaPassword) || nuevaPassword.Length < 8)
            throw AppException.Validacion("La clave tiene que tener al menos 8 caracteres.");

        var usuario = await repository.UsuarioAsync(id, usuarioId, cancellationToken)
            ?? throw AppException.RegistroNoExiste();

        // La clave es de la persona (TUR-2): vale para todas sus cuentas.
        usuario.Acceso.PasswordHash = passwordService.Encriptar(nuevaPassword);
        await uow.GuardarAsync(cancellationToken);
    }

    public async Task<TenantUsuarioDto> CambiarEmailUsuarioAsync(int id, int usuarioId, string nuevoEmail, CancellationToken cancellationToken = default)
    {
        // El login busca en minúsculas.
        var email = (nuevoEmail ?? string.Empty).Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email))
            throw AppException.Validacion("Ingresá el email nuevo.");

        var usuario = await repository.UsuarioAsync(id, usuarioId, cancellationToken)
            ?? throw AppException.RegistroNoExiste();

        // El email es de la persona (TUR-2): cambia el login de todas sus cuentas.
        if (usuario.Acceso.Email != email)
        {
            if (await repository.EmailUsuarioEnUsoAsync(email, cancellationToken))
                throw AppException.Conflicto($"El email '{email}' ya está en uso.");

            usuario.Acceso.Email = email;
            // El índice único cubre la carrera entre el chequeo y el guardado.
            await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.AccesoEmail, $"El email '{email}' ya está en uso.", cancellationToken);
        }

        return new TenantUsuarioDto
        {
            Id = usuario.Id,
            Nombre = usuario.Acceso.Nombre,
            Email = usuario.Acceso.Email,
            Rol = usuario.Rol,
            Activo = usuario.Activo
        };
    }

    private static void Reactivar(Tenant tenant)
    {
        tenant.Estado = CteEstadosTenant.Activo;
        tenant.MotivoSuspension = null;
        tenant.SuspendidoEn = null;
        tenant.SuspensionAutomatica = false;
    }

    private async Task GuardarEstadoAsync(Tenant tenant, CancellationToken cancellationToken)
    {
        await uow.GuardarAsync(cancellationToken);

        // Sin esto, las sesiones abiertas siguen entrando hasta que venza el caché.
        tenantEstadoService.InvalidarCache(tenant.Id);
    }

    private static string ValidarEspecialidad(string? valor)
    {
        var especialidad = (valor ?? string.Empty).Trim().ToLowerInvariant();
        if (!CteEspecialidades.Todas.Contains(especialidad))
            throw AppException.Validacion($"Especialidad inválida. Valores posibles: {string.Join(", ", CteEspecialidades.Todas)}.");
        return especialidad;
    }

    private static string? ValidarPlan(string? valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return null;
        var plan = valor.Trim().ToLowerInvariant();
        if (CtePlanes.Buscar(plan) is null)
            throw AppException.Validacion($"Plan inválido. Valores posibles: {string.Join(", ", CtePlanes.Todos.Select(p => p.Clave))}.");
        return plan;
    }

    public async Task<TenantDto> VincularWhatsappAsync(int id, int? telefonoId, CancellationToken cancellationToken = default)
    {
        var tenant = await repository.GetByIdAsync(id, cancellationToken)
            ?? throw AppException.RegistroNoExiste();

        // Se valida contra el gateway antes de guardar: un id mal tipeado dejaría a la cuenta
        // mandando avisos que nunca salen, o peor, por el número de otro cliente del gateway.
        if (telefonoId is int telefono)
        {
            if (!gateway.Configurado)
                throw AppException.Conflicto("El gateway de WhatsApp no está configurado en este entorno.");

            var existe = await gateway.ExisteTelefonoAsync(telefono, cancellationToken);
            if (existe is null)
                throw AppException.ServicioNoDisponible("No se pudo contactar al gateway de WhatsApp. Volvé a intentar.");
            if (existe == false)
                throw AppException.RegistroNoExiste();
        }

        // El estado de sesión que se conocía era del teléfono anterior: el nuevo arranca sin dato
        // hasta que el gateway avise.
        if (tenant.WhatsappTelefonoId != telefonoId)
        {
            tenant.WhatsappEstadoSesion = null;
            tenant.WhatsappEstadoDesde = null;
            tenant.WhatsappUltimoAvisoId = null;
        }

        tenant.WhatsappTelefonoId = telefonoId;
        await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.TenantWhatsappTelefono,
            "Ese teléfono ya está vinculado a otra cuenta.", cancellationToken);

        return Mapear(tenant);
    }

    private DateTime Ahora() => reloj.GetUtcNow().UtcDateTime;

    private async Task<TenantDetalleDto> DetalleAsync(Tenant t, CancellationToken cancellationToken)
    {
        var detalle = new TenantDetalleDto();
        Completar(detalle, t, Ahora());
        detalle.WhatsappEstadoDesde = t.WhatsappEstadoDesde;
        detalle.Usuarios = (await repository.UsuariosAsync(t.Id, cancellationToken)).Select(u => new TenantUsuarioDto
        {
            Id = u.Id,
            Nombre = u.Acceso.Nombre,
            Email = u.Acceso.Email,
            Rol = u.Rol,
            Activo = u.Activo
        }).ToList();
        detalle.Pagos = (await repository.PagosAsync(t.Id, cancellationToken)).Select(MapearPago).ToList();
        detalle.Extras =
        [
            new() { Etiqueta = "Especialidad", Valor = PlataformaInfoService.EtiquetaEspecialidad(t.Especialidad) },
            new()
            {
                Etiqueta = "Términos de uso",
                Valor = t.TerminosVersionAceptada is null
                    ? "Sin aceptar"
                    : t.TerminosVersionAceptada == CteTerminos.VersionVigente
                        ? $"Aceptados (versión {t.TerminosVersionAceptada})"
                        : $"Versión vieja ({t.TerminosVersionAceptada}): tiene que aceptar la {CteTerminos.VersionVigente}"
            },
        ];
        return detalle;
    }

    private static TenantDto Mapear(Tenant t, DateTime ahora)
    {
        var dto = new TenantDto();
        Completar(dto, t, ahora);
        return dto;
    }

    private TenantDto Mapear(Tenant t) => Mapear(t, Ahora());

    private static void Completar(TenantDto dto, Tenant t, DateTime ahora)
    {
        dto.Id = t.Id;
        dto.Nombre = t.Nombre;
        dto.Especialidad = t.Especialidad;
        dto.Estado = t.Estado;
        dto.Plan = t.Plan;
        dto.FechaAlta = t.FechaAlta;
        dto.FechaProximoPago = t.FechaProximoPago;
        dto.FechaFinGracia = t.FechaFinGracia;
        dto.SituacionPago = VencimientoTenant.Situacion(t.FechaProximoPago, t.FechaFinGracia, ahora);
        dto.MotivoSuspension = t.MotivoSuspension;
        dto.SuspendidoEn = t.SuspendidoEn;
        dto.SuspensionAutomatica = t.SuspensionAutomatica;
        dto.WhatsappTelefonoId = t.WhatsappTelefonoId;
        dto.WhatsappEstadoSesion = t.WhatsappEstadoSesion;
        dto.TerminosVersionAceptada = t.TerminosVersionAceptada;
        dto.TerminosAceptadosEn = t.TerminosAceptadosEn;
    }

    private static PagoSuscripcionDto MapearPago(PagoSuscripcion p) => new()
    {
        Id = p.Id,
        TenantId = p.TenantId,
        Monto = p.Monto,
        PeriodoDesde = p.PeriodoDesde,
        PeriodoHasta = p.PeriodoHasta,
        FechaRegistro = p.FechaRegistro,
        RegistradoPor = p.RegistradoPor
    };
}
