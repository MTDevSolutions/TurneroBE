using Shared.DTOs.Whatsapp;

namespace Application.Interfaces;

public interface IRespuestaWhatsappService
{
    /// <summary>True si el secreto del header coincide con el configurado (comparación en tiempo constante).</summary>
    bool SecretoValido(string? secreto);

    /// <summary>Procesa la respuesta de un paciente: confirma o cancela su próximo turno.</summary>
    Task ProcesarAsync(WebhookEntranteDto mensaje, CancellationToken cancellationToken = default);

    /// <summary>Igual, para un mensaje que llegó por la API oficial (Wabix Oficial). El texto ya viene
    /// traducido (un botón "Sí, voy" llega como "sí").</summary>
    Task ProcesarOficialAsync(int tenantId, string metaMensajeId, string? numero, string? texto,
        DateTime recibidoEn, CancellationToken cancellationToken = default);
}
