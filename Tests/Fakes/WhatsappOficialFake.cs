using Application.Interfaces;
using Shared.Constantes;

namespace Tests.Fakes;

/// <summary>Fake de IWhatsappOficial: registra textos, plantillas, altas y bajas.</summary>
public class WhatsappOficialFake : IWhatsappOficial
{
    public bool ConfiguradoFake { get; set; } = true;
    public bool Configurado => ConfiguradoFake;

    public Queue<RespuestaEnvioGateway> Respuestas { get; } = new();
    public List<(string PhoneNumberId, string Destino, string Texto)> Textos { get; } = [];
    public List<(string PhoneNumberId, string Destino, EnvioPlantillaMeta Envio)> Plantillas { get; } = [];
    public List<(string PhoneNumberId, string Nombre)> PlantillasCreadas { get; } = [];
    public List<string> Links { get; } = [];
    public List<string> Bajas { get; } = [];

    /// <summary>Null = el servicio no respondió al pedir el link.</summary>
    public string? Link { get; set; } = "https://wa.example.com/signup/abc";

    private RespuestaEnvioGateway Siguiente()
        => Respuestas.Count > 0 ? Respuestas.Dequeue() : new RespuestaEnvioGateway(201, $"wamid.{Textos.Count + Plantillas.Count}", null);

    public Task<RespuestaEnvioGateway> EnviarTextoAsync(string phoneNumberId, string destino, string texto, CancellationToken cancellationToken = default)
    {
        Textos.Add((phoneNumberId, destino, texto));
        return Task.FromResult(Siguiente());
    }

    public Task<RespuestaEnvioGateway> EnviarPlantillaAsync(string phoneNumberId, string destino, EnvioPlantillaMeta envio, CancellationToken cancellationToken = default)
    {
        Plantillas.Add((phoneNumberId, destino, envio));
        return Task.FromResult(Siguiente());
    }

    public Task<string?> CrearLinkAltaAsync(string externalRef, CancellationToken cancellationToken = default)
    {
        Links.Add(externalRef);
        return Task.FromResult(Link);
    }

    public Task<bool> CrearPlantillaAsync(string phoneNumberId, CtePlantillasMeta.Definicion plantilla, CancellationToken cancellationToken = default)
    {
        PlantillasCreadas.Add((phoneNumberId, plantilla.Nombre));
        return Task.FromResult(true);
    }

    public Task<bool> DesconectarAsync(string phoneNumberId, CancellationToken cancellationToken = default)
    {
        Bajas.Add(phoneNumberId);
        return Task.FromResult(true);
    }
}
