namespace Application.UseCases.Auth;

/// <summary>Una cuenta en la que trabaja una persona, con lo que hace falta para elegirla y entrar.</summary>
public record CuentaDeAcceso(
    int UsuarioId,
    int TenantId,
    string Rol,
    bool UsuarioActivo,
    DateTime? AceptadoEn,
    string TenantNombre,
    string Especialidad,
    string EstadoTenant,
    string? ColorPrincipal)
{
    /// <summary>La persona puede trabajar en esta cuenta: activa en ella y con la invitación aceptada.</summary>
    public bool Habilitada => UsuarioActivo && AceptadoEn is not null;

    public bool Suspendida => !string.Equals(EstadoTenant, Shared.Constantes.CteEstadosTenant.Activo, StringComparison.OrdinalIgnoreCase);
}
