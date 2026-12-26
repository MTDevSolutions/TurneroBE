using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Exceptions;
using Application.Interfaces;
using Application.UseCases.Security_Context;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Constantes;
using Shared.DTOs.Whatsapp;
using Shared.Settings;

namespace Application.Services;

/// <summary>
/// Canal oficial de WhatsApp (API de Meta) a través de Wabix Oficial. La profesional conecta su número
/// con el alta de Meta (link de un solo uso con external_ref = id de la cuenta); Wabix Oficial avisa
/// "account_connected" y desde ahí los avisos salen por la API oficial. Las cuentas que no lo conectan
/// siguen con el gateway (Baileys) sin ningún cambio.
/// </summary>
public class WhatsappOficialService(
    ITenantContext tenantContext,
    ITenantRepository tenants,
    IWhatsappOficial oficial,
    IRespuestaWhatsappService respuestas,
    IUnitOfWork uow,
    IOptions<WhatsappOficialSettings> opciones,
    TimeProvider reloj,
    ILogger<WhatsappOficialService> logger) : IWhatsappOficialService
{
    private const string PrefijoFirma = "sha256=";

    public async Task<WhatsappOficialEstadoDto> EstadoAsync(CancellationToken cancellationToken = default)
    {
        var tenant = await TenantDelRequestAsync(cancellationToken);
        return new WhatsappOficialEstadoDto
        {
            Disponible = oficial.Configurado,
            Conectado = tenant.WhatsappOficialPhoneNumberId is not null,
            Numero = tenant.WhatsappOficialNumero,
            ConectadoEn = tenant.WhatsappOficialConectadoEn,
        };
    }

    public async Task<WhatsappOficialLinkDto> ConectarAsync(CancellationToken cancellationToken = default)
    {
        SoloTitular("Solo el titular de la cuenta puede conectar WhatsApp.");
        if (!oficial.Configurado)
            throw AppException.Conflicto("WhatsApp oficial todavía no está disponible.");

        var tenant = await TenantDelRequestAsync(cancellationToken);
        if (tenant.WhatsappOficialPhoneNumberId is not null)
            throw AppException.Conflicto("La cuenta ya tiene un WhatsApp oficial conectado. Desconectalo primero.");

        var url = await oficial.CrearLinkAltaAsync(tenant.Id.ToString(CultureInfo.InvariantCulture), cancellationToken)
            ?? throw AppException.ServicioNoDisponible("No se pudo iniciar la conexión con WhatsApp. Volvé a intentar.");
        return new WhatsappOficialLinkDto { Url = url };
    }

    public async Task DesconectarAsync(CancellationToken cancellationToken = default)
    {
        SoloTitular("Solo el titular de la cuenta puede desconectar WhatsApp.");
        var tenant = await TenantDelRequestAsync(cancellationToken);
        if (tenant.WhatsappOficialPhoneNumberId is not string phoneNumberId)
            return;

        // Si Wabix Oficial no responde igual se desconecta acá: lo que manda el turnero es esta columna.
        if (!await oficial.DesconectarAsync(phoneNumberId, cancellationToken))
            logger.LogWarning("No se pudo avisar a Wabix Oficial la baja del número {PhoneNumberId} de la cuenta {TenantId}.", phoneNumberId, tenant.Id);

        tenant.WhatsappOficialPhoneNumberId = null;
        tenant.WhatsappOficialNumero = null;
        tenant.WhatsappOficialConectadoEn = null;
        await uow.GuardarAsync(cancellationToken);
    }

    /// <summary>
    /// Vuelve a pedir todas las plantillas para el número conectado (TUR-5: cuentas conectadas antes de que
    /// existiera una plantilla nueva). Las que ya existen Meta las rechaza y no pasa nada. Devuelve cuántas se crearon.
    /// </summary>
    public async Task<int> CrearPlantillasAsync(CancellationToken cancellationToken = default)
    {
        SoloTitular("Solo el titular de la cuenta puede actualizar las plantillas de WhatsApp.");
        var tenant = await TenantDelRequestAsync(cancellationToken);
        if (tenant.WhatsappOficialPhoneNumberId is not string phoneNumberId)
            throw AppException.Conflicto("La cuenta no tiene un WhatsApp oficial conectado.");

        var creadas = 0;
        foreach (var plantilla in CtePlantillasMeta.Todas)
            if (await oficial.CrearPlantillaAsync(phoneNumberId, plantilla, cancellationToken))
                creadas++;
        return creadas;
    }

    public bool FirmaValida(ReadOnlySpan<byte> cuerpo, string? firma)
    {
        var secreto = opciones.Value.WebhookSecret;
        if (string.IsNullOrEmpty(secreto) || string.IsNullOrEmpty(firma) || !firma.StartsWith(PrefijoFirma, StringComparison.Ordinal))
            return false;

        var esperada = Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secreto), cuerpo));
        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(firma[PrefijoFirma.Length..]), Encoding.ASCII.GetBytes(esperada));
    }

    public async Task ProcesarEventoAsync(WebhookOficialDto evento, CancellationToken cancellationToken = default)
    {
        switch (evento.Type)
        {
            case "account_connected":
                await CuentaConectadaAsync(evento, cancellationToken);
                break;
            case "message":
                await MensajeAsync(evento, cancellationToken);
                break;
            default:
                // status, message_template_status_update, account_update...: por ahora solo se registran.
                logger.LogDebug("Evento de Wabix Oficial {Tipo} sin acción.", evento.Type);
                break;
        }
    }

    private async Task CuentaConectadaAsync(WebhookOficialDto evento, CancellationToken ct)
    {
        if (!int.TryParse(evento.ExternalRef, NumberStyles.None, CultureInfo.InvariantCulture, out var tenantId)
            || string.IsNullOrWhiteSpace(evento.PhoneNumberId))
        {
            logger.LogWarning("Alta oficial sin cuenta o sin número válidos (ref '{Ref}').", evento.ExternalRef);
            return;
        }

        var tenant = await tenants.GetByIdAsync(tenantId, ct);
        if (tenant is null)
        {
            logger.LogWarning("Alta oficial para la cuenta {TenantId}, que no existe.", tenantId);
            return;
        }

        var duenio = await tenants.IdPorWhatsappOficialAsync(evento.PhoneNumberId, ct);
        if (duenio is not null && duenio != tenantId)
        {
            logger.LogWarning("El número oficial {PhoneNumberId} ya es de la cuenta {Duenio}: no se asigna a {TenantId}.", evento.PhoneNumberId, duenio, tenantId);
            return;
        }

        tenant.WhatsappOficialPhoneNumberId = evento.PhoneNumberId;
        tenant.WhatsappOficialNumero = Recortar(evento.DisplayPhoneNumber, 30);
        tenant.WhatsappOficialConectadoEn = reloj.GetUtcNow().UtcDateTime;
        await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.TenantWhatsappOficial,
            "Ese número de WhatsApp ya está conectado a otra cuenta.", ct);

        // Las plantillas se crean en la cuenta de WhatsApp de la profesional. Sin el token del request:
        // si Wabix Oficial deja de esperar la respuesta, la creación igual tiene que terminar. Una que ya
        // existía (reconexión) vuelve como rechazada y no pasa nada.
        foreach (var plantilla in CtePlantillasMeta.Todas)
        {
            if (!await oficial.CrearPlantillaAsync(evento.PhoneNumberId, plantilla, CancellationToken.None))
                logger.LogInformation("La plantilla {Plantilla} no se creó para la cuenta {TenantId} (rechazada o ya existente).", plantilla.Nombre, tenantId);
        }
    }

    private async Task MensajeAsync(WebhookOficialDto evento, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(evento.PhoneNumberId) || evento.Message is not { ValueKind: JsonValueKind.Object } m)
            return;

        // La cuenta sale del número que recibió el mensaje, no de lo que diga el evento.
        if (await tenants.IdPorWhatsappOficialAsync(evento.PhoneNumberId, ct) is not int tenantId)
        {
            logger.LogWarning("Mensaje oficial para el número {PhoneNumberId}, que no es de ninguna cuenta.", evento.PhoneNumberId);
            return;
        }

        var id = Texto(m, "id");
        if (string.IsNullOrEmpty(id))
            return;

        var numero = Texto(m, "from") ?? evento.Contact?.WaId;
        var recibido = long.TryParse(Texto(m, "timestamp"), NumberStyles.None, CultureInfo.InvariantCulture, out var unix)
            ? DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime
            : default;

        await respuestas.ProcesarOficialAsync(tenantId, id, numero, TextoDelMensaje(m), recibido, ct);
    }

    /// <summary>
    /// Lo que escribió o tocó el paciente, como texto para el intérprete de Sí/No. Los botones de las
    /// plantillas traen payload SI / NO; un tipo sin texto (audio, imagen) queda vacío.
    /// </summary>
    public static string TextoDelMensaje(JsonElement m)
    {
        switch (Texto(m, "type"))
        {
            case "text":
                return m.TryGetProperty("text", out var t) ? Texto(t, "body") ?? "" : "";
            case "button":
                if (!m.TryGetProperty("button", out var b))
                    return "";
                return Texto(b, "payload") switch
                {
                    CtePlantillasMeta.PayloadSi => "sí",
                    CtePlantillasMeta.PayloadNo => "no",
                    _ => Texto(b, "text") ?? "",
                };
            case "interactive":
                return m.TryGetProperty("interactive", out var i) && i.TryGetProperty("button_reply", out var r)
                    ? Texto(r, "title") ?? ""
                    : "";
            default:
                return "";
        }
    }

    private static string? Texto(JsonElement e, string propiedad)
        => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()
            : null;

    private static string? Recortar(string? s, int max) => s is { Length: > 0 } && s.Length > max ? s[..max] : s;

    private void SoloTitular(string mensaje)
    {
        if (tenantContext.Rol != CteRoles.Admin)
            throw AppException.SinPermiso(mensaje);
    }

    private async Task<Domain.Entities.Tenant> TenantDelRequestAsync(CancellationToken ct)
    {
        var tenantId = tenantContext.TenantId ?? throw AppException.SinPermiso("La sesión no pertenece a una cuenta.");
        return await tenants.GetByIdAsync(tenantId, ct) ?? throw AppException.RegistroNoExiste();
    }
}
