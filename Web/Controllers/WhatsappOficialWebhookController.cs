using System.Text.Json;
using Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Shared.DTOs.Whatsapp;
using Shared.Responses;
using Swashbuckle.AspNetCore.Annotations;

namespace Web.Controllers;

/// <summary>
/// Eventos de Wabix Oficial (API oficial de Meta): alta terminada, mensajes y botones de los pacientes.
/// Lo llama el servicio, no un usuario: se autentica con X-Signature (HMAC-SHA256 del body crudo), así
/// que el body se lee a mano antes de deserializarlo. Responde 200 a lo que no se arregla reintentando.
/// </summary>
[ApiController]
[Route("api/webhooks/whatsapp-oficial")]
[AllowAnonymous]
[Tags("WhatsApp")]
public class WhatsappOficialWebhookController(IWhatsappOficialService oficialService) : ControllerBase
{
    private const string HeaderFirma = "X-Signature";
    private const int MaxBytes = 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [HttpPost]
    [Consumes("application/json")]
    [SwaggerOperation(Summary = "Evento de WhatsApp oficial (webhook de Wabix Oficial)",
        Description = "account_connected guarda el número de la cuenta; message aplica el Sí/No igual que el gateway. 401 si la firma no coincide.")]
    public async Task<ActionResult<BaseResponse<object>>> Recibir(CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, cancellationToken);
        if (buffer.Length > MaxBytes)
            return BadRequest(BaseResponse<object>.Fail("Evento demasiado grande."));

        var cuerpo = buffer.ToArray();
        if (!oficialService.FirmaValida(cuerpo, Request.Headers[HeaderFirma].ToString()))
            return Unauthorized(BaseResponse<object>.Fail("Firma de webhook inválida."));

        WebhookOficialDto? evento;
        try
        {
            evento = JsonSerializer.Deserialize<WebhookOficialDto>(cuerpo, Json);
        }
        catch (JsonException)
        {
            return BadRequest(BaseResponse<object>.Fail("Evento inválido."));
        }

        if (evento is not null)
            await oficialService.ProcesarEventoAsync(evento, cancellationToken);
        return Ok(BaseResponse<object>.Ok(null!));
    }
}
