namespace Shared.Settings;

/// <summary>
/// Sección "WhatsappOficial" de appsettings: el servicio Wabix Oficial (API oficial de Meta, Cloud API).
/// Sin BaseUrl o ApiKey, el canal oficial queda apagado y todas las cuentas siguen con el gateway.
/// </summary>
public class WhatsappOficialSettings
{
    public const string Seccion = "WhatsappOficial";

    /// <summary>URL pública de wabix-oficial (ej. https://wa.mtdevapp.com).</summary>
    public string BaseUrl { get; set; } = "";

    /// <summary>API key del cliente "Turnix" en wabix-oficial (Authorization: Bearer).</summary>
    public string ApiKey { get; set; } = "";

    /// <summary>Secreto con el que wabix-oficial firma los eventos (X-Signature: sha256=HMAC del body).
    /// Vacío = el webhook rechaza todo (401).</summary>
    public string WebhookSecret { get; set; } = "";

    public int TimeoutSegundos { get; set; } = 15;
}
