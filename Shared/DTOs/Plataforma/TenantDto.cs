namespace Shared.DTOs.Plataforma;

/// <summary>Fila de la lista de cuentas de la consola de superadmin.</summary>
public class TenantDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = null!;
    public string Especialidad { get; set; } = null!;
    public string Estado { get; set; } = null!;
    public string? Plan { get; set; }
    public DateTime FechaAlta { get; set; }
    public DateTime? FechaProximoPago { get; set; }
    public DateTime? FechaFinGracia { get; set; }

    /// <summary>Ver CteSituacionPago: sin_fecha | al_dia | por_vencer | en_gracia | vencida.</summary>
    public string SituacionPago { get; set; } = null!;

    public string? MotivoSuspension { get; set; }
    public DateTime? SuspendidoEn { get; set; }

    /// <summary>True si la suspendió el sistema por falta de pago (un cobro la reactiva).</summary>
    public bool SuspensionAutomatica { get; set; }

    public int? WhatsappTelefonoId { get; set; }

    /// <summary>Último estado de sesión que avisó el gateway (CteSesionWhatsapp); null = sin dato.</summary>
    public string? WhatsappEstadoSesion { get; set; }

    /// <summary>Versión de términos aceptada; null si la cuenta todavía no los aceptó.</summary>
    public string? TerminosVersionAceptada { get; set; }
    public DateTime? TerminosAceptadosEn { get; set; }
}
