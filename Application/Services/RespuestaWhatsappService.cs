using System.Security.Cryptography;
using System.Text;
using Application.Helpers;
using Application.Interfaces;
using Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Shared.Constantes;
using Shared.DTOs.Whatsapp;
using Shared.Settings;

namespace Application.Services;

/// <summary>
/// Respuestas de los pacientes que entrega el gateway. "Sí" confirma y "No" cancela el próximo
/// turno del paciente (libera el horario y avisa al profesional en su celular personal). Cualquier
/// otra cosa queda registrada sin tocar la agenda.
/// La cuenta sale de la Etiqueta del teléfono en el gateway (el id de la cuenta), y el paciente se
/// busca solo dentro de esa cuenta: un mismo celular puede ser paciente de dos profesionales.
/// </summary>
public class RespuestaWhatsappService(
    IOptions<WhatsappGatewaySettings> opciones,
    ITenantRepository tenants,
    IRespuestaWhatsappRepository respuestas,
    IMensajeEntranteRepository entrantes,
    IMensajeWhatsappRepository salientes,
    IPlantillaMensajeRepository plantillas,
    RegistroHistorialTurno registro,
    IUnitOfWork uow,
    TimeProvider reloj,
    ILogger<RespuestaWhatsappService> logger) : IRespuestaWhatsappService
{
    private const int MaxLargoTexto = 2000;
    private const string MotivoCancelacion = "Canceló por WhatsApp.";

    public bool SecretoValido(string? secreto)
    {
        var esperado = opciones.Value.WebhookSecret;
        if (string.IsNullOrEmpty(esperado) || string.IsNullOrEmpty(secreto))
            return false;

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(secreto), Encoding.UTF8.GetBytes(esperado));
    }

    public async Task ProcesarAsync(WebhookEntranteDto mensaje, CancellationToken cancellationToken = default)
    {
        // Lo que no se puede atribuir a una cuenta se ignora (y se responde 200): reintentarlo no lo arregla.
        if (!int.TryParse(mensaje.Etiqueta, out var tenantId))
        {
            logger.LogWarning("Respuesta de WhatsApp {Id} sin una etiqueta de cuenta válida ('{Etiqueta}').", mensaje.Id, mensaje.Etiqueta);
            return;
        }

        var tenant = await tenants.WhatsappInfoAsync(tenantId, cancellationToken);
        if (tenant is null || tenant.Estado != CteEstadosTenant.Activo)
        {
            logger.LogWarning("Respuesta de WhatsApp {Id} para la cuenta {TenantId}, que no existe o no está activa.", mensaje.Id, tenantId);
            return;
        }

        // Sin teléfono vinculado (o sin los términos vigentes) la cuenta no opera por WhatsApp: si al
        // gateway le quedó una etiqueta vieja o mal cargada, no se tocan turnos con ella.
        if (tenant.WhatsappTelefonoId is null || tenant.TerminosVersionAceptada != CteTerminos.VersionVigente)
        {
            logger.LogWarning("Respuesta de WhatsApp {Id} para la cuenta {TenantId}, que no tiene WhatsApp vinculado o no aceptó los términos.", mensaje.Id, tenantId);
            return;
        }

        if (await entrantes.ExisteAsync(mensaje.Id, cancellationToken))
            return; // reintento del gateway: ya se procesó

        var entrante = new MensajeEntrante { GatewayMensajeId = mensaje.Id };
        await RegistrarYAplicarAsync(entrante, tenantId, tenant.Nombre, mensaje.Numero, mensaje.Texto, mensaje.RecibidoEn,
            CteIndices.MensajeEntranteGateway, cancellationToken);
    }

    public async Task ProcesarOficialAsync(int tenantId, string metaMensajeId, string? numero, string? texto,
        DateTime recibidoEn, CancellationToken cancellationToken = default)
    {
        var tenant = await tenants.WhatsappInfoAsync(tenantId, cancellationToken);
        if (tenant is null || tenant.Estado != CteEstadosTenant.Activo || !tenant.UsaOficial)
        {
            logger.LogWarning("Mensaje oficial {Id} para la cuenta {TenantId}, que no existe, no está activa o no usa la API oficial.", metaMensajeId, tenantId);
            return;
        }

        if (await entrantes.ExisteMetaAsync(metaMensajeId, cancellationToken))
            return; // Meta reintenta: ya se procesó

        var entrante = new MensajeEntrante { MetaMensajeId = metaMensajeId };
        await RegistrarYAplicarAsync(entrante, tenantId, tenant.Nombre, numero, texto, recibidoEn,
            CteIndices.MensajeEntranteMeta, cancellationToken);
    }

    private async Task RegistrarYAplicarAsync(MensajeEntrante entrante, int tenantId, string profesional,
        string? crudo, string? texto, DateTime recibidoEn, string indiceUnico, CancellationToken cancellationToken)
    {
        // Puede venir null explícito (por ejemplo, un audio sin texto).
        crudo ??= string.Empty;
        texto ??= string.Empty;

        var ahora = reloj.GetUtcNow().UtcDateTime;
        var numero = TelefonoWhatsappHelper.Normalizar(crudo)
            ?? new string(crudo.Where(char.IsAsciiDigit).ToArray());

        entrante.TenantId = tenantId;
        entrante.Numero = numero.Length > 20 ? numero[..20] : numero;
        entrante.Texto = texto.Length > MaxLargoTexto ? texto[..MaxLargoTexto] : texto;
        entrante.RecibidoEn = recibidoEn == default ? ahora : DateTime.SpecifyKind(recibidoEn, DateTimeKind.Utc);
        entrante.ProcesadoEn = ahora;
        entrantes.Agregar(entrante);

        entrante.Resultado = await AplicarAsync(entrante, tenantId, profesional, numero, ahora, cancellationToken);

        await uow.GuardarTraduciendoDuplicadoAsync(indiceUnico, "Ese mensaje ya se procesó.", cancellationToken);
    }

    private async Task<string> AplicarAsync(MensajeEntrante entrante, int tenantId, string profesional, string numero, DateTime ahora, CancellationToken ct)
    {
        var paciente = await respuestas.PacientePorCelularAsync(tenantId, numero, ct);
        if (paciente is null)
            return CteRespuestasWhatsapp.PacienteDesconocido;
        entrante.PacienteId = paciente.Id;

        var turno = await respuestas.ProximoTurnoVivoAsync(tenantId, paciente.Id, ahora, ct);
        if (turno is null)
            return CteRespuestasWhatsapp.SinTurno;

        var intencion = InterpreteRespuesta.Interpretar(entrante.Texto);
        var propios = intencion == IntencionRespuesta.NoEntendida
            ? new Dictionary<string, string>()
            : await plantillas.TextosAsync(tenantId, ct);
        string Texto(string clave) => TextosWhatsapp.Armar(clave, turno, profesional, propios);

        switch (intencion)
        {
            case IntencionRespuesta.Confirmar:
                entrante.TurnoId = turno.Id;
                if (turno.Estado == CteEstadosTurno.Pendiente)
                {
                    turno.Estado = CteEstadosTurno.Confirmado;
                    registro.Estado(turno, CteEstadosTurno.Pendiente, CteHistorialTurno.OrigenPaciente, Respondio(entrante.Texto));
                }
                Responder(tenantId, turno, CteMensajesWhatsapp.TipoConfirmacionRecibida, turno.Paciente.Celular,
                    Texto(CtePlantillasMensaje.ConfirmacionRecibida), ahora);
                return CteRespuestasWhatsapp.Confirmo;

            case IntencionRespuesta.Cancelar:
                entrante.TurnoId = turno.Id;
                var estadoAntes = turno.Estado;
                turno.Estado = CteEstadosTurno.Cancelado;
                turno.CanceladoPor = CteEstadosTurno.CanceladoPorPaciente;
                turno.MotivoCancelacion = MotivoCancelacion;
                registro.Estado(turno, estadoAntes, CteHistorialTurno.OrigenPaciente, Respondio(entrante.Texto));
                Responder(tenantId, turno, CteMensajesWhatsapp.TipoCancelacionRecibida, turno.Paciente.Celular,
                    Texto(CtePlantillasMensaje.CancelacionRecibida), ahora);

                // A la profesional y a las secretarias que lo tienen activado (TUR-5).
                foreach (var celular in await respuestas.CelularesParaAvisosAsync(tenantId, ct))
                    Responder(tenantId, turno, CteMensajesWhatsapp.TipoAvisoProfesional, celular,
                        Texto(CtePlantillasMensaje.AvisoProfesional), ahora);
                return CteRespuestasWhatsapp.Cancelo;

            default:
                // Un "gracias" o una pregunta no se contestan solos: lo ve el profesional en la ficha.
                entrante.TurnoId = turno.Id;
                return CteRespuestasWhatsapp.NoEntendido;
        }
    }

    // "respondió por WhatsApp: «Sí, ahí estaré»" (recortado: el texto completo queda en MensajesEntrantes).
    private static string Respondio(string? texto)
    {
        var limpio = (texto ?? string.Empty).Trim().ReplaceLineEndings(" ");
        if (limpio.Length > 60) limpio = limpio[..59] + "…";
        return $"respondió por WhatsApp: «{limpio}»";
    }

    private void Responder(int tenantId, Turno turno, string tipo, string destino, string texto, DateTime ahora)
        => salientes.Agregar(new MensajeWhatsapp
        {
            TenantId = tenantId,
            TurnoId = turno.Id,
            Tipo = tipo,
            Destino = destino,
            Texto = texto,
            Estado = CteMensajesWhatsapp.Pendiente,
            ProximoIntentoEn = ahora,
            CreadoEn = ahora,
        });
}
