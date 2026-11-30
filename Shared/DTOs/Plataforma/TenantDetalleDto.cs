namespace Shared.DTOs.Plataforma;

/// <summary>Detalle de una cuenta para la consola: lo de la lista más usuarios, cobros y datos propios del producto.</summary>
public class TenantDetalleDto : TenantDto
{
    public DateTime? WhatsappEstadoDesde { get; set; }

    public List<TenantUsuarioDto> Usuarios { get; set; } = [];

    /// <summary>Cobros registrados, el más nuevo primero.</summary>
    public List<PagoSuscripcionDto> Pagos { get; set; } = [];

    /// <summary>Datos que solo tiene este producto, listos para mostrar (la consola no los interpreta).</summary>
    public List<DatoExtraDto> Extras { get; set; } = [];
}

public class TenantUsuarioDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = null!;
    public string Email { get; set; } = null!;
    public string Rol { get; set; } = null!;
    public bool Activo { get; set; }
}

public class DatoExtraDto
{
    public string Etiqueta { get; set; } = null!;
    public string? Valor { get; set; }
}
