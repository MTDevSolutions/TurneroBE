using Shared.Constantes;

namespace Application.Interfaces;

/// <summary>Plantilla de Meta lista para mandar: la definición y el valor de cada variable, en orden.</summary>
public sealed record EnvioPlantillaMeta(CtePlantillasMeta.Definicion Plantilla, IReadOnlyList<string> Valores);

/// <summary>
/// Wabix Oficial: el servicio que habla con la API oficial de Meta (Cloud API) por las cuentas que
/// conectaron su número con el alta de Meta. Igual que el gateway, nunca lanza por fallas del servicio.
/// </summary>
public interface IWhatsappOficial
{
    /// <summary>False si falta BaseUrl o ApiKey: el canal oficial está apagado en este entorno.</summary>
    bool Configurado { get; }

    /// <summary>Texto libre: solo llega si el paciente escribió en las últimas 24 h.</summary>
    Task<RespuestaEnvioGateway> EnviarTextoAsync(string phoneNumberId, string destino, string texto, CancellationToken cancellationToken = default);

    Task<RespuestaEnvioGateway> EnviarPlantillaAsync(string phoneNumberId, string destino, EnvioPlantillaMeta envio, CancellationToken cancellationToken = default);

    /// <summary>Link de alta de un solo uso. Null si el servicio no responde.</summary>
    Task<string?> CrearLinkAltaAsync(string externalRef, CancellationToken cancellationToken = default);

    /// <summary>Crea la plantilla en la cuenta de WhatsApp del número. False si Meta la rechazó o ya existía.</summary>
    Task<bool> CrearPlantillaAsync(string phoneNumberId, CtePlantillasMeta.Definicion plantilla, CancellationToken cancellationToken = default);

    /// <summary>Deja de operar el número en Wabix Oficial. False si no se pudo avisar.</summary>
    Task<bool> DesconectarAsync(string phoneNumberId, CancellationToken cancellationToken = default);
}
