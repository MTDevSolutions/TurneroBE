using Application.Exceptions;
using Application.Helpers;
using Application.Interfaces;
using Application.Interfaces.Auth;
using Application.UseCases.Auth;
using Application.UseCases.Security_Context;
using Domain.Entities;
using Shared.Constantes;
using Shared.DTOs.Equipo;

namespace Application.Services;

/// <summary>
/// El equipo de la cuenta (TUR-3). La profesional suma a su secretaria:
/// <list type="bullet">
/// <item>Email nuevo en Turnix: se crea la persona con una clave temporal que se muestra una sola vez.</item>
/// <item>Email que ya existe: queda una invitación (AceptadoEn null) que la persona acepta o rechaza al entrar.</item>
/// </list>
/// Seguridad: la profesional solo puede generarle una clave nueva a alguien que no trabaja en ninguna otra
/// cuenta. Si no, podría entrar como esa persona y elegir la agenda de otra profesional.
/// </summary>
public class EquipoService(
    IUsuarioRepository usuarios,
    IAccesoRepository accesos,
    ISucursalRepository sucursales,
    IPasswordService passwordService,
    IUsuarioEstadoService usuarioEstado,
    ITenantContext tenantContext,
    ISecurityContextService currentUser,
    IUnitOfWork uow,
    TimeProvider reloj) : IEquipoService
{
    public async Task<List<MiembroEquipoDto>> ListarAsync(CancellationToken cancellationToken = default)
    {
        ExigirTitular();
        var equipo = await usuarios.ListarEquipoAsync(cancellationToken);
        var cantidades = await usuarios.CantidadCuentasAsync(equipo.Select(u => u.AccesoId).Distinct().ToList(), cancellationToken);
        return equipo
            .OrderBy(u => u.Rol == CteRoles.Admin ? 0 : 1)
            .ThenBy(u => u.Acceso.Nombre)
            .Select(u => Mapear(u, cantidades.GetValueOrDefault(u.AccesoId, 1)))
            .ToList();
    }

    public async Task<SumarMiembroResultadoDto> SumarAsync(SumarMiembroDto dto, CancellationToken cancellationToken = default)
    {
        ExigirTitular();
        var email = AutenticacionUsuario.Normalizar(dto.Email);
        if (string.IsNullOrEmpty(email))
            throw AppException.Validacion("Falta el email.");
        var celular = NormalizarCelular(dto.Celular);
        var ahora = reloj.GetUtcNow().UtcDateTime;

        var existente = await accesos.GetByEmailAsync(email, cancellationToken);
        if (existente is not null)
        {
            if (await usuarios.GetPorAccesoAsync(existente.Id, cancellationToken) is { } yaEsta)
                throw AppException.Conflicto(yaEsta.AceptadoEn is null
                    ? $"Ya invitaste a {email}: falta que acepte."
                    : $"{email} ya está en tu equipo.");
            if (!existente.Activo)
                throw AppException.Conflicto($"No se puede sumar a {email}. Escribile al soporte de Turnix.");

            // Invitación: nada de la persona cambia hasta que la acepte (ni nombre ni clave).
            var invitada = await Nuevo(existente, celular, aceptadoEn: null, cancellationToken);
            await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.UsuarioAccesoTenant, $"{email} ya está en tu equipo.", cancellationToken);
            return new SumarMiembroResultadoDto { Miembro = Mapear(invitada, cuentas: 2), Invitacion = true };
        }

        var nombre = dto.Nombre?.Trim();
        if (string.IsNullOrEmpty(nombre))
            throw AppException.Validacion("Falta el nombre.");

        var clave = GeneradorClaveTemporal.Generar();
        var acceso = new Acceso
        {
            Nombre = nombre,
            Email = email,
            PasswordHash = passwordService.Encriptar(clave),
            DebeCambiarClave = true,
            Activo = true,
            FechaAlta = ahora
        };
        accesos.Agregar(acceso);
        var usuario = await Nuevo(acceso, celular, aceptadoEn: ahora, cancellationToken);
        await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.AccesoEmail, $"El email '{email}' ya está en uso.", cancellationToken);
        return new SumarMiembroResultadoDto { Miembro = Mapear(usuario, cuentas: 1), ClaveTemporal = clave };
    }

    public async Task<MiembroEquipoDto> EditarAsync(int id, EditarMiembroDto dto, CancellationToken cancellationToken = default)
    {
        ExigirTitular();
        var usuario = await Obtener(id, cancellationToken);
        var celular = NormalizarCelular(dto.Celular);
        // Al celular de la profesional le llegan las cancelaciones de los pacientes: no puede quedar vacío.
        if (celular is null && usuario.Rol == CteRoles.Admin)
            throw AppException.Validacion("El celular del titular es obligatorio: ahí le llegan las cancelaciones.");
        usuario.Celular = celular;
        await uow.GuardarAsync(cancellationToken);
        return await MapearAsync(usuario, cancellationToken);
    }

    public async Task<MiembroEquipoDto> DesactivarAsync(int id, CancellationToken cancellationToken = default)
    {
        ExigirTitular();
        var usuario = await Obtener(id, cancellationToken);
        ExigirSecretaria(usuario, "desactivar");
        if (usuario.AceptadoEn is null)
            throw AppException.Conflicto("Todavía no aceptó la invitación: cancelala en lugar de desactivarla.");

        usuario.Activo = false;
        await uow.GuardarAsync(cancellationToken);
        usuarioEstado.InvalidarCache(usuario.Id);
        return await MapearAsync(usuario, cancellationToken);
    }

    public async Task<MiembroEquipoDto> ReactivarAsync(int id, CancellationToken cancellationToken = default)
    {
        ExigirTitular();
        var usuario = await Obtener(id, cancellationToken);
        ExigirSecretaria(usuario, "reactivar");

        usuario.Activo = true;
        await uow.GuardarAsync(cancellationToken);
        usuarioEstado.InvalidarCache(usuario.Id);
        return await MapearAsync(usuario, cancellationToken);
    }

    public async Task<ClaveTemporalDto> ResetearClaveAsync(int id, CancellationToken cancellationToken = default)
    {
        ExigirTitular();
        var usuario = await Obtener(id, cancellationToken);
        ExigirSecretaria(usuario, "cambiarle la clave");
        if (usuario.AceptadoEn is null)
            throw AppException.Conflicto("Todavía no aceptó la invitación: ya tiene su clave de Turnix.");

        // La regla de seguridad de TUR-3: con otra cuenta (en cualquier estado) la clave no es de esta profesional.
        var cuentas = (await usuarios.CantidadCuentasAsync([usuario.AccesoId], cancellationToken)).GetValueOrDefault(usuario.AccesoId, 1);
        if (cuentas > 1)
            throw AppException.Conflicto("Esta persona también trabaja en otra agenda de Turnix: la clave se la resetea el soporte.");

        var clave = GeneradorClaveTemporal.Generar();
        usuario.Acceso.PasswordHash = passwordService.Encriptar(clave);
        usuario.Acceso.DebeCambiarClave = true;
        await uow.GuardarAsync(cancellationToken);
        return new ClaveTemporalDto { ClaveTemporal = clave };
    }

    public async Task CancelarInvitacionAsync(int id, CancellationToken cancellationToken = default)
    {
        ExigirTitular();
        var usuario = await Obtener(id, cancellationToken);
        if (usuario.AceptadoEn is not null)
            throw AppException.Conflicto("Ya aceptó la invitación: si no querés que siga, desactivala.");

        usuarios.Quitar(usuario);
        await uow.GuardarAsync(cancellationToken);
    }

    // ---------- helpers ----------

    private async Task<Usuario> Nuevo(Acceso acceso, string? celular, DateTime? aceptadoEn, CancellationToken cancellationToken)
    {
        // Usuario.SucursalId es obligatorio: el primer consultorio activo (o cualquiera) de la cuenta.
        var consultorio = (await sucursales.ListarActivasAsync(cancellationToken)).FirstOrDefault()
            ?? (await sucursales.ListarAsync(cancellationToken)).FirstOrDefault()
            ?? throw AppException.Conflicto("La cuenta no tiene consultorio cargado.");

        var usuario = new Usuario
        {
            Acceso = acceso,
            AccesoId = acceso.Id,
            SucursalId = consultorio.Id,
            Rol = CteRoles.Secretaria,
            Celular = celular,
            Activo = true,
            AceptadoEn = aceptadoEn
        };
        usuarios.Agregar(usuario);
        return usuario;
    }

    private async Task<Usuario> Obtener(int id, CancellationToken cancellationToken)
        => await usuarios.GetConAccesoAsync(id, cancellationToken) ?? throw AppException.RegistroNoExiste();

    private void ExigirTitular()
    {
        if (tenantContext.Rol != CteRoles.Admin)
            throw AppException.SinPermiso("Solo el titular de la cuenta maneja el equipo.");
    }

    private void ExigirSecretaria(Usuario usuario, string accion)
    {
        if (usuario.Id == currentUser.Id)
            throw AppException.Validacion("Esto no se puede hacer con tu propio usuario.");
        if (usuario.Rol != CteRoles.Secretaria)
            throw AppException.SinPermiso($"Solo se puede {accion} a alguien del equipo con rol secretaria.");
    }

    private static string? NormalizarCelular(string? celular)
    {
        if (string.IsNullOrWhiteSpace(celular))
            return null;
        return TelefonoWhatsappHelper.Normalizar(celular)
            ?? throw AppException.Validacion("El celular no es válido. Cargalo con código de área, sin 0 ni 15 (ej. 11 2345-6789).");
    }

    private async Task<MiembroEquipoDto> MapearAsync(Usuario u, CancellationToken cancellationToken)
        => Mapear(u, (await usuarios.CantidadCuentasAsync([u.AccesoId], cancellationToken)).GetValueOrDefault(u.AccesoId, 1));

    private MiembroEquipoDto Mapear(Usuario u, int cuentas)
    {
        var estado = u.AceptadoEn is null ? CteEquipo.Invitacion
            : u.Activo ? CteEquipo.Activa
            : CteEquipo.Desactivada;
        var esYo = u.Id != 0 && u.Id == currentUser.Id;
        return new MiembroEquipoDto
        {
            Id = u.Id,
            Nombre = u.Acceso.Nombre,
            Email = u.Acceso.Email,
            Rol = u.Rol,
            Celular = u.Celular,
            Estado = estado,
            EsYo = esYo,
            TieneOtrasCuentas = cuentas > 1,
            PuedeResetearClave = !esYo && u.Rol == CteRoles.Secretaria && estado != CteEquipo.Invitacion && cuentas <= 1
        };
    }
}
