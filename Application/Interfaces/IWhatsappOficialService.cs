using Shared.DTOs.Whatsapp;

namespace Application.Interfaces;

/// <summary>WhatsApp por la API oficial de Meta (Wabix Oficial): conexión de la cuenta y eventos que llegan.</summary>
public interface IWhatsappOficialService
{
    /// <summary>Estado del canal oficial de la cuenta del request.</summary>
    Task<WhatsappOficialEstadoDto> EstadoAsync(CancellationToken cancellationToken = default);

    /// <summary>Link de alta con Meta para la cuenta del request. Solo el titular (admin).</summary>
    Task<WhatsappOficialLinkDto> ConectarAsync(CancellationToken cancellationToken = default);

    /// <summary>Desconecta el número oficial: la cuenta vuelve al gateway (si tiene teléfono vinculado). Solo el titular.</summary>
    Task DesconectarAsync(CancellationToken cancellationToken = default);

    /// <summary>Vuelve a pedir las plantillas de Meta del número conectado; devuelve cuántas se crearon (las existentes no cuentan).</summary>
    Task<int> CrearPlantillasAsync(CancellationToken cancellationToken = default);

    /// <summary>True si X-Signature (sha256=HMAC del body con el secreto) coincide, en tiempo constante.</summary>
    bool FirmaValida(ReadOnlySpan<byte> cuerpo, string? firma);

    /// <summary>Evento de Wabix Oficial ya validado: alta terminada, mensaje del paciente o estado de entrega.</summary>
    Task ProcesarEventoAsync(WebhookOficialDto evento, CancellationToken cancellationToken = default);
}
