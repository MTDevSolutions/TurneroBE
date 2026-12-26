using Application.Exceptions;
using Application.Interfaces;
using Application.Interfaces.Auth;
using Domain.Entities;

namespace Application.UseCases.Auth;

/// <summary>Resultado del login: la persona, las cuentas en las que puede trabajar (activa y aceptada)
/// y las invitaciones que tiene pendientes (TUR-3).</summary>
public record ResultadoLogin(Acceso Acceso, List<CuentaDeAcceso> Cuentas, List<CuentaDeAcceso> Invitaciones)
{
    /// <summary>Una sola cuenta y ninguna invitación: se entra directo, como antes de TUR-2.</summary>
    public CuentaDeAcceso? Unica => Cuentas.Count == 1 && Invitaciones.Count == 0 ? Cuentas[0] : null;
}

/// <summary>
/// Login de las personas que trabajan en una o varias cuentas (TUR-2). El email es único global y
/// pertenece al <see cref="Acceso"/>; de ahí salen sus cuentas. Con una sola se entra directo; con
/// varias se elige (las suspendidas se ven pero no se pueden elegir). También cambia la propia clave.
/// </summary>
public class AutenticacionUsuario(
    IAccesoRepository accesos,
    IUsuarioRepository usuarios,
    IPasswordService passwordService,
    IUnitOfWork uow,
    TimeProvider reloj)
{
    public const int LargoMinimoClave = 8;

    public async Task<ResultadoLogin> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        var acceso = await accesos.GetByEmailAsync(Normalizar(email), cancellationToken);
        if (acceso is null)
        {
            passwordService.VerificarDummy(password);
            throw AppException.CredencialesInvalidas();
        }

        // La password se verifica ANTES que cualquier otra condición: si el estado se chequeara primero,
        // un 403 sin password válida delataría qué emails existen (y salteando BCrypt, también el timing).
        if (!passwordService.Verificar(password, acceso.PasswordHash))
            throw AppException.CredencialesInvalidas();
        if (!acceso.Activo)
            throw AppException.UsuarioInactivo();

        var todas = await usuarios.CuentasDeAccesoAsync(acceso.Id, cancellationToken);
        var cuentas = Habilitadas(todas);
        var invitaciones = Pendientes(todas);

        // Las invitaciones también dejan entrar: al selector, para aceptarlas o rechazarlas.
        if (invitaciones.Count == 0)
        {
            if (cuentas.Count == 0)
                throw AppException.UsuarioInactivo();
            // Con una sola cuenta, o si todas están suspendidas, se avisa como siempre.
            if (cuentas.All(c => c.Suspendida))
                throw AppException.TenantSuspendido();
        }

        return new ResultadoLogin(acceso, cuentas, invitaciones);
    }

    /// <summary>Las cuentas en las que puede trabajar la persona (para el selector).</summary>
    public async Task<List<CuentaDeAcceso>> CuentasAsync(int accesoId, CancellationToken cancellationToken = default)
    {
        await AccesoActivoAsync(accesoId, cancellationToken);
        return Habilitadas(await usuarios.CuentasDeAccesoAsync(accesoId, cancellationToken));
    }

    // ---------- Invitaciones (TUR-3) ----------

    /// <summary>Invitaciones pendientes de la persona: cuentas que la sumaron y todavía no aceptó.</summary>
    public async Task<List<CuentaDeAcceso>> InvitacionesAsync(int accesoId, CancellationToken cancellationToken = default)
    {
        await AccesoActivoAsync(accesoId, cancellationToken);
        return Pendientes(await usuarios.CuentasDeAccesoAsync(accesoId, cancellationToken));
    }

    /// <summary>Aceptar: desde ahí la cuenta aparece en el selector. Solo una invitación propia y pendiente.</summary>
    public async Task AceptarInvitacionAsync(int accesoId, int usuarioId, CancellationToken cancellationToken = default)
    {
        await AccesoActivoAsync(accesoId, cancellationToken);
        var invitacion = await usuarios.GetInvitacionAsync(usuarioId, accesoId, cancellationToken)
            ?? throw AppException.RegistroNoExiste();
        invitacion.AceptadoEn = reloj.GetUtcNow().UtcDateTime;
        await uow.GuardarAsync(cancellationToken);
    }

    /// <summary>Rechazar: se borra (nunca trabajó ahí). La profesional la puede volver a invitar.</summary>
    public async Task RechazarInvitacionAsync(int accesoId, int usuarioId, CancellationToken cancellationToken = default)
    {
        await AccesoActivoAsync(accesoId, cancellationToken);
        var invitacion = await usuarios.GetInvitacionAsync(usuarioId, accesoId, cancellationToken)
            ?? throw AppException.RegistroNoExiste();
        usuarios.Quitar(invitacion);
        await uow.GuardarAsync(cancellationToken);
    }

    private static List<CuentaDeAcceso> Habilitadas(IEnumerable<CuentaDeAcceso> todas)
        => todas.Where(c => c.Habilitada).OrderBy(c => c.Suspendida).ThenBy(c => c.TenantNombre).ToList();

    private static List<CuentaDeAcceso> Pendientes(IEnumerable<CuentaDeAcceso> todas)
        => todas.Where(c => c.Invitacion).OrderBy(c => c.TenantNombre).ToList();

    /// <summary>
    /// Entrar a una cuenta (después del login con varias, o para cambiar de agenda). Solo una cuenta donde
    /// la persona está activa y aceptada, y que no esté suspendida.
    /// </summary>
    public async Task<(Acceso Acceso, CuentaDeAcceso Cuenta)> ElegirCuentaAsync(int accesoId, int tenantId, CancellationToken cancellationToken = default)
    {
        var acceso = await AccesoActivoAsync(accesoId, cancellationToken);
        var cuenta = (await usuarios.CuentasDeAccesoAsync(accesoId, cancellationToken))
            .FirstOrDefault(c => c.TenantId == tenantId && c.Habilitada)
            ?? throw AppException.SinPermiso("No tenés acceso a esa cuenta.");
        if (cuenta.Suspendida)
            throw AppException.TenantSuspendido();
        return (acceso, cuenta);
    }

    public async Task CambiarClaveAsync(int accesoId, string actual, string nueva, CancellationToken cancellationToken = default)
    {
        var acceso = await AccesoActivoAsync(accesoId, cancellationToken);
        if (!passwordService.Verificar(actual ?? string.Empty, acceso.PasswordHash))
            throw AppException.Validacion("La clave actual no es correcta.");
        if (string.IsNullOrWhiteSpace(nueva) || nueva.Length < LargoMinimoClave)
            throw AppException.Validacion($"La clave nueva tiene que tener al menos {LargoMinimoClave} caracteres.");
        if (nueva == actual)
            throw AppException.Validacion("La clave nueva tiene que ser distinta de la actual.");

        acceso.PasswordHash = passwordService.Encriptar(nueva);
        acceso.DebeCambiarClave = false;
        await uow.GuardarAsync(cancellationToken);
    }

    private async Task<Acceso> AccesoActivoAsync(int accesoId, CancellationToken cancellationToken)
    {
        var acceso = await accesos.GetByIdAsync(accesoId, cancellationToken)
            ?? throw AppException.CredencialesInvalidas();
        if (!acceso.Activo)
            throw AppException.UsuarioInactivo();
        return acceso;
    }

    /// <summary>El login busca en minúsculas y sin espacios.</summary>
    public static string Normalizar(string? email) => (email ?? string.Empty).Trim().ToLowerInvariant();
}
