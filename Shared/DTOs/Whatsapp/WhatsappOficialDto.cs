using System.Text.Json;
using System.Text.Json.Serialization;

namespace Shared.DTOs.Whatsapp;

/// <summary>Estado del WhatsApp oficial (API de Meta) de la cuenta.</summary>
public class WhatsappOficialEstadoDto
{
    /// <summary>False si el canal oficial no está configurado en este entorno: no se ofrece el botón.</summary>
    public bool Disponible { get; set; }

    public bool Conectado { get; set; }

    /// <summary>Número tal como lo muestra Meta (ej. +54 9 11 5555-0000).</summary>
    public string? Numero { get; set; }

    public DateTime? ConectadoEn { get; set; }
}

/// <summary>Link de un solo uso (1 h) para el alta de WhatsApp con Meta (Embedded Signup).</summary>
public class WhatsappOficialLinkDto
{
    public string Url { get; set; } = null!;
}

/// <summary>
/// Evento que reenvía Wabix Oficial, firmado con X-Signature. Solo se leen los campos que usa el turnero:
/// account_connected (terminó el alta), message (mensaje o botón del paciente) y status (entrega).
/// </summary>
public class WebhookOficialDto
{
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("external_ref")] public string? ExternalRef { get; set; }
    [JsonPropertyName("phone_number_id")] public string? PhoneNumberId { get; set; }
    [JsonPropertyName("display_phone_number")] public string? DisplayPhoneNumber { get; set; }
    [JsonPropertyName("contact")] public ContactoOficialDto? Contact { get; set; }

    /// <summary>El mensaje tal cual lo manda Meta (text, button, interactive...).</summary>
    [JsonPropertyName("message")] public JsonElement? Message { get; set; }
}

public class ContactoOficialDto
{
    [JsonPropertyName("wa_id")] public string? WaId { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
}
