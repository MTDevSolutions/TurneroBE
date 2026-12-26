namespace Shared.Constantes;

/// <summary>
/// Nombres de los índices únicos que el código traduce a un mensaje de negocio.
/// Viven acá y no en la configuración de EF para que el nombre que se declara en
/// <c>TurneroContext</c> y el que se busca al traducir el duplicado no puedan
/// separarse con un rename.
/// </summary>
public static class CteIndices
{
    /// <summary>Único entre no nulos: un teléfono del gateway pertenece a una sola cuenta.</summary>
    public const string TenantWhatsappTelefono = "UX_Tenants_WhatsappTelefonoId";

    /// <summary>Email único global de la persona que entra (identificador del login, TUR-2).</summary>
    public const string AccesoEmail = "UX_Accesos_Email";

    /// <summary>Único (AccesoId, TenantId): una persona está a lo sumo una vez en cada cuenta.</summary>
    public const string UsuarioAccesoTenant = "UX_Usuarios_AccesoId_TenantId";

    /// <summary>Único (TenantId, Celular): un celular identifica a un solo paciente de la cuenta.</summary>
    public const string PacienteCelular = "UX_Pacientes_TenantId_Celular";

    /// <summary>Exclusion constraint: dos turnos vivos de la misma cuenta no se superponen.</summary>
    public const string TurnoSinSolapamiento = "EX_Turnos_SinSolapamiento";

    /// <summary>Único: el gateway reintenta el webhook, y una misma respuesta no se procesa dos veces.</summary>
    public const string MensajeEntranteGateway = "UX_MensajesEntrantes_GatewayMensajeId";

    /// <summary>Único entre no nulos: Meta reintenta los webhooks y un mismo mensaje (wamid) no se procesa dos veces.</summary>
    public const string MensajeEntranteMeta = "UX_MensajesEntrantes_MetaMensajeId";

    /// <summary>Único entre no nulos: un número de la API oficial pertenece a una sola cuenta.</summary>
    public const string TenantWhatsappOficial = "UX_Tenants_WhatsappOficialPhoneNumberId";

    /// <summary>Único (TenantId, Clave): una sola versión propia de cada mensaje por cuenta.</summary>
    public const string PlantillaMensajeClave = "UX_PlantillasMensaje_TenantId_Clave";

    /// <summary>Único (TenantId, Fecha): un día propio sin atención se marca una sola vez.</summary>
    public const string DiaNoLaborableFecha = "UX_DiasNoLaborables_TenantId_Fecha";
}
