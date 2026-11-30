namespace Shared.DTOs.Plataforma;

/// <summary>
/// Lo que la consola de superadmin necesita saber del producto para armar sus pantallas sin código
/// propio: nombre, planes, plazos y los campos del alta y de la edición.
/// </summary>
public class PlataformaInfoDto
{
    /// <summary>Versión del contrato de plataforma que implementa esta API.</summary>
    public int VersionContrato { get; set; }
    public string Producto { get; set; } = null!;
    public string TerminoTenant { get; set; } = null!;
    public int DiasGracia { get; set; }
    public int DiasPorVencer { get; set; }
    public bool WhatsappConfigurado { get; set; }
    public List<PlanDto> Planes { get; set; } = [];

    /// <summary>Campos del body de <c>POST /api/tenants</c>, en orden. Clave = nombre de la propiedad en camelCase.</summary>
    public List<CampoFormularioDto> CamposAlta { get; set; } = [];

    /// <summary>Campos propios del producto en <c>PUT /api/tenants/{id}</c>, además de nombre, plan y fechas.</summary>
    public List<CampoFormularioDto> CamposEdicion { get; set; } = [];
}

public class PlanDto
{
    public string Clave { get; set; } = null!;
    public string Nombre { get; set; } = null!;

    /// <summary>Null = a definir.</summary>
    public decimal? PrecioMensual { get; set; }
}

public class CampoFormularioDto
{
    public string Clave { get; set; } = null!;
    public string Etiqueta { get; set; } = null!;

    /// <summary>texto | email | password | celular | opciones | plan</summary>
    public string Tipo { get; set; } = null!;

    public bool Requerido { get; set; }
    public int? MinLargo { get; set; }
    public int? MaxLargo { get; set; }

    /// <summary>Agrupa el formulario: cuenta | sucursal | admin.</summary>
    public string Grupo { get; set; } = null!;

    public string? Ayuda { get; set; }

    /// <summary>Solo para Tipo = opciones.</summary>
    public List<OpcionDto>? Opciones { get; set; }
}

public class OpcionDto
{
    public string Valor { get; set; } = null!;
    public string Etiqueta { get; set; } = null!;
}
