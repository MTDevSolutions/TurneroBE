using Application.Interfaces;
using Shared.Constantes;
using Shared.DTOs.Plataforma;

namespace Application.Services;

/// <summary>
/// Lo que la consola de superadmin (común a todas las apps) necesita de Turnix. Los campos del alta
/// tienen que coincidir con <see cref="TenantCrearDto"/>: la Clave es la propiedad en camelCase.
/// </summary>
public class PlataformaInfoService(IWhatsappGateway gateway) : IPlataformaInfoService
{
    /// <summary>Versión del contrato de plataforma. Subirla si cambia algo que la consola tenga que saber.</summary>
    public const int VersionContrato = 1;

    private static readonly (string Valor, string Etiqueta)[] Especialidades =
    [
        (CteEspecialidades.Fonoaudiologia, "Fonoaudiología"),
        (CteEspecialidades.Psicologia, "Psicología"),
        (CteEspecialidades.MedicinaGeneral, "Medicina general"),
        (CteEspecialidades.Otra, "Otra"),
    ];

    public static string EtiquetaEspecialidad(string valor)
        => Especialidades.FirstOrDefault(e => e.Valor == valor).Etiqueta ?? valor;

    public PlataformaInfoDto Obtener() => new()
    {
        VersionContrato = VersionContrato,
        Producto = CtePlataforma.Producto,
        TerminoTenant = CtePlataforma.TerminoTenant,
        DiasGracia = CtePlataforma.DiasGracia,
        DiasPorVencer = CtePlataforma.DiasPorVencer,
        WhatsappConfigurado = gateway.Configurado,
        Planes = CtePlanes.Todos.Select(p => new PlanDto { Clave = p.Clave, Nombre = p.Nombre, PrecioMensual = p.PrecioMensual }).ToList(),
        CamposAlta =
        [
            Texto("nombre", "Nombre de la cuenta", "cuenta", 150, ayuda: "Ej. Lic. Ana Pérez o el nombre del consultorio."),
            EspecialidadCampo(),
            new() { Clave = "plan", Etiqueta = "Plan", Tipo = "plan", Requerido = false, Grupo = "cuenta" },
            Texto("consultorioNombre", "Nombre del consultorio", "sucursal", 150),
            Texto("consultorioDireccion", "Dirección del consultorio", "sucursal", 250, requerido: false),
            Texto("adminNombre", "Nombre del profesional", "admin", 150),
            new() { Clave = "adminEmail", Etiqueta = "Email (para entrar)", Tipo = "email", Requerido = true, MaxLargo = 255, Grupo = "admin" },
            new() { Clave = "adminPassword", Etiqueta = "Clave inicial", Tipo = "password", Requerido = true, MinLargo = 8, Grupo = "admin" },
            new()
            {
                Clave = "adminCelular", Etiqueta = "Celular personal", Tipo = "celular", Requerido = true, MaxLargo = 30, Grupo = "admin",
                Ayuda = "Ahí le llegan los avisos de cancelación. Con código de área, sin 0 ni 15."
            },
        ],
        CamposEdicion = [EspecialidadCampo()],
    };

    private static CampoFormularioDto Texto(string clave, string etiqueta, string grupo, int max, bool requerido = true, string? ayuda = null)
        => new() { Clave = clave, Etiqueta = etiqueta, Tipo = "texto", Requerido = requerido, MaxLargo = max, Grupo = grupo, Ayuda = ayuda };

    private static CampoFormularioDto EspecialidadCampo() => new()
    {
        Clave = "especialidad",
        Etiqueta = "Especialidad",
        Tipo = "opciones",
        Requerido = true,
        Grupo = "cuenta",
        Opciones = Especialidades.Select(e => new OpcionDto { Valor = e.Valor, Etiqueta = e.Etiqueta }).ToList()
    };
}
