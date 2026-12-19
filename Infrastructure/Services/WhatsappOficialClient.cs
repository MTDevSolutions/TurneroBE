using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Application.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Constantes;
using Shared.Settings;

namespace Infrastructure.Services;

/// <summary>
/// HttpClient tipado contra Wabix Oficial (API oficial de Meta). Igual que el del gateway: nunca deja
/// escapar una falla del servicio ni de configuración; solo propaga si el llamador cancela.
/// </summary>
public class WhatsappOficialClient(
    HttpClient http,
    IOptions<WhatsappOficialSettings> opciones,
    ILogger<WhatsappOficialClient> logger) : IWhatsappOficial
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly WhatsappOficialSettings _cfg = opciones.Value;

    public bool Configurado => !string.IsNullOrWhiteSpace(_cfg.BaseUrl) && !string.IsNullOrWhiteSpace(_cfg.ApiKey);

    public Task<RespuestaEnvioGateway> EnviarTextoAsync(string phoneNumberId, string destino, string texto, CancellationToken cancellationToken = default)
        => EnviarAsync(new JsonObject
        {
            ["phone_number_id"] = phoneNumberId,
            ["to"] = destino,
            ["text"] = texto,
        }, cancellationToken);

    public Task<RespuestaEnvioGateway> EnviarPlantillaAsync(string phoneNumberId, string destino, EnvioPlantillaMeta envio, CancellationToken cancellationToken = default)
    {
        var componentes = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "body",
                ["parameters"] = new JsonArray(envio.Valores
                    .Select(v => (JsonNode)new JsonObject { ["type"] = "text", ["text"] = ParametroValido(v) })
                    .ToArray()),
            },
        };

        // El payload de cada botón es lo que vuelve cuando el paciente lo toca (SI / NO).
        for (var i = 0; i < envio.Plantilla.Botones.Count; i++)
        {
            componentes.Add(new JsonObject
            {
                ["type"] = "button",
                ["sub_type"] = "quick_reply",
                ["index"] = i.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["parameters"] = new JsonArray(new JsonObject { ["type"] = "payload", ["payload"] = envio.Plantilla.Botones[i].Payload }),
            });
        }

        return EnviarAsync(new JsonObject
        {
            ["phone_number_id"] = phoneNumberId,
            ["to"] = destino,
            ["type"] = "template",
            ["template"] = new JsonObject
            {
                ["name"] = envio.Plantilla.Nombre,
                ["language"] = new JsonObject { ["code"] = CtePlantillasMeta.Idioma },
                ["components"] = componentes,
            },
        }, cancellationToken);
    }

    public async Task<string?> CrearLinkAltaAsync(string externalRef, CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = Request(HttpMethod.Post, "v1/signup-links");
            request.Content = JsonContent.Create(new JsonObject { ["external_ref"] = externalRef }, options: Json);
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Wabix Oficial respondió HTTP {Status} al pedir un link de alta.", (int)response.StatusCode);
                return null;
            }
            return (await LeerAsync(response, cancellationToken))?["url"]?.GetValue<string>();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo pedir el link de alta a Wabix Oficial.");
            return null;
        }
    }

    public async Task<bool> CrearPlantillaAsync(string phoneNumberId, CtePlantillasMeta.Definicion plantilla, CancellationToken cancellationToken = default)
    {
        var componentes = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "BODY",
                ["text"] = plantilla.Cuerpo,
                ["example"] = new JsonObject
                {
                    ["body_text"] = new JsonArray(new JsonArray(plantilla.Ejemplo.Select(e => (JsonNode)JsonValue.Create(e)!).ToArray())),
                },
            },
        };
        if (plantilla.Botones.Count > 0)
        {
            componentes.Add(new JsonObject
            {
                ["type"] = "BUTTONS",
                ["buttons"] = new JsonArray(plantilla.Botones
                    .Select(b => (JsonNode)new JsonObject { ["type"] = "QUICK_REPLY", ["text"] = b.Texto })
                    .ToArray()),
            });
        }

        try
        {
            using var request = Request(HttpMethod.Post, "v1/templates");
            request.Content = JsonContent.Create(new JsonObject
            {
                ["phone_number_id"] = phoneNumberId,
                ["name"] = plantilla.Nombre,
                ["language"] = CtePlantillasMeta.Idioma,
                ["category"] = CtePlantillasMeta.Categoria,
                ["components"] = componentes,
            }, options: Json);
            using var response = await http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
                return true;

            var cuerpo = await LeerAsync(response, cancellationToken);
            logger.LogInformation("Meta no creó la plantilla {Plantilla}: {Error}", plantilla.Nombre, cuerpo?["error"]?.ToString());
            return false;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo crear la plantilla {Plantilla} en Wabix Oficial.", plantilla.Nombre);
            return false;
        }
    }

    public async Task<bool> DesconectarAsync(string phoneNumberId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = Request(HttpMethod.Delete, $"v1/accounts/{Uri.EscapeDataString(phoneNumberId)}");
            using var response = await http.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.NotFound;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo desconectar el número {PhoneNumberId} en Wabix Oficial.", phoneNumberId);
            return false;
        }
    }

    private async Task<RespuestaEnvioGateway> EnviarAsync(JsonObject cuerpo, CancellationToken cancellationToken)
    {
        try
        {
            using var request = Request(HttpMethod.Post, "v1/messages");
            request.Content = JsonContent.Create(cuerpo, options: Json);
            using var response = await http.SendAsync(request, cancellationToken);
            var status = (int)response.StatusCode;
            var respuesta = await LeerAsync(response, cancellationToken);

            return response.IsSuccessStatusCode
                ? new RespuestaEnvioGateway(status, respuesta?["id"]?.GetValue<string>(), null)
                : new RespuestaEnvioGateway(status, null, respuesta?["error"]?.ToString() ?? $"Wabix Oficial respondió HTTP {status}.");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            logger.LogWarning(ex, "No se pudo contactar a Wabix Oficial para enviar.");
            return new RespuestaEnvioGateway(null, null, "No se pudo contactar a Wabix Oficial.");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error en la configuración de WhatsappOficial (BaseUrl o ApiKey inválida).");
            return new RespuestaEnvioGateway(null, null, "Error de configuración de WhatsApp oficial.");
        }
    }

    private HttpRequestMessage Request(HttpMethod metodo, string ruta)
    {
        var request = new HttpRequestMessage(metodo, new Uri(new Uri(_cfg.BaseUrl.TrimEnd('/') + "/"), ruta));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _cfg.ApiKey);
        return request;
    }

    // Meta rechaza parámetros con saltos de línea, tabs o más de 4 espacios seguidos.
    private static string ParametroValido(string valor)
    {
        var limpio = string.Join(' ', valor.Split((char[])['\n', '\r', '\t'], StringSplitOptions.RemoveEmptyEntries)).Trim();
        while (limpio.Contains("     ", StringComparison.Ordinal))
            limpio = limpio.Replace("     ", " ", StringComparison.Ordinal);
        return limpio.Length == 0 ? "-" : limpio;
    }

    private static async Task<JsonNode?> LeerAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            return await response.Content.ReadFromJsonAsync<JsonNode>(Json, ct);
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or InvalidOperationException)
        {
            return null;
        }
    }
}
