using Application.Helpers;
using Application.Interfaces;
using Application.UseCases.Security_Context;
using Domain.Entities;
using Shared.Constantes;

namespace Application.Services;

/// <summary>
/// Único punto que escribe el historial de los turnos: lo usan la agenda, los turnos fijos, el proceso
/// que extiende las series y las respuestas por WhatsApp. Anota en el mismo scope (se guarda con el
/// SaveChanges de quien llama) y toma el usuario de la sesión cuando el origen es una persona.
/// El TenantId va explícito: el webhook y los workers no tienen cuenta en contexto.
/// </summary>
public class RegistroHistorialTurno(
    IHistorialTurnoRepository historial,
    ISecurityContextService usuario,
    TimeProvider reloj)
{
    private static readonly Dictionary<string, string> NombreEstado = new()
    {
        [CteEstadosTurno.Pendiente] = "sin confirmar",
        [CteEstadosTurno.Confirmado] = "confirmado",
        [CteEstadosTurno.Cancelado] = "cancelado",
        [CteEstadosTurno.Atendido] = "atendido",
        [CteEstadosTurno.Ausente] = "no vino",
    };

    /// <summary>Id del usuario de la sesión, o null si no hay (webhook, workers).</summary>
    public int? UsuarioActual => usuario.Id > 0 ? usuario.Id : null;

    public void Creado(Turno turno, string origen, string? detalle = null)
        => Anotar(turno, origen, CteHistorialTurno.Creado, detalle);

    /// <summary>Cambio de horario o de duración. <paramref name="extra"/> se agrega al final (ej. "vuelve a sin confirmar").</summary>
    public void Movido(Turno turno, DateTime inicioAntes, DateTime finAntes, string origen, string? extra = null)
    {
        var detalle = HoraArgentina.ALocal(inicioAntes).Date == HoraArgentina.ALocal(turno.Inicio).Date
            ? $"{HoraArgentina.Fecha(turno.Inicio)}: de {Rango(inicioAntes, finAntes)} a {Rango(turno.Inicio, turno.Fin)}"
            : $"del {HoraArgentina.Fecha(inicioAntes)} {Rango(inicioAntes, finAntes)} al {HoraArgentina.Fecha(turno.Inicio)} {Rango(turno.Inicio, turno.Fin)}";
        Anotar(turno, origen, CteHistorialTurno.Movido, Unir(detalle, extra));
    }

    /// <summary>
    /// Cambio de estado (el turno ya tiene el estado nuevo). Si pasó a cancelado se anota como
    /// cancelación, con el motivo si lo hay.
    /// </summary>
    public void Estado(Turno turno, string estadoAnterior, string origen, string? extra = null)
    {
        if (turno.Estado == CteEstadosTurno.Cancelado)
        {
            Anotar(turno, origen, CteHistorialTurno.Cancelado, Unir(turno.MotivoCancelacion, extra));
            return;
        }
        var detalle = $"{Nombre(estadoAnterior)} → {Nombre(turno.Estado)}";
        Anotar(turno, origen, CteHistorialTurno.Estado, Unir(detalle, extra));
    }

    public void Editado(Turno turno, string detalle, string origen)
        => Anotar(turno, origen, CteHistorialTurno.Editado, detalle);

    private void Anotar(Turno turno, string origen, string accion, string? detalle)
    {
        detalle = string.IsNullOrWhiteSpace(detalle) ? null : detalle.Trim();
        if (detalle is { Length: > CteHistorialTurno.MaxDetalle })
            detalle = detalle[..(CteHistorialTurno.MaxDetalle - 1)] + "…";

        historial.Agregar(new HistorialTurno
        {
            // Un turno nuevo todavía no tiene TenantId (lo completa SaveChanges): en ese caso también lo
            // completa para esta fila. Uno existente lo trae, y se copia (webhook y workers no tienen cuenta).
            TenantId = turno.TenantId,
            Turno = turno,
            TurnoId = turno.Id,
            UsuarioId = origen == CteHistorialTurno.OrigenUsuario ? UsuarioActual : null,
            Origen = origen,
            Accion = accion,
            Detalle = detalle,
            Fecha = reloj.GetUtcNow().UtcDateTime,
        });
    }

    internal static string Nombre(string estado) => NombreEstado.GetValueOrDefault(estado, estado);

    private static string Rango(DateTime inicio, DateTime fin) => $"{HoraArgentina.Hora(inicio)} a {HoraArgentina.Hora(fin)}";

    private static string? Unir(string? a, string? b)
        => string.IsNullOrWhiteSpace(a) ? b : string.IsNullOrWhiteSpace(b) ? a : $"{a} · {b}";
}
