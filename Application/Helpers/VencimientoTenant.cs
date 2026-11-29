using Shared.Constantes;

namespace Application.Helpers;

/// <summary>
/// Reglas del vencimiento de la suscripción: qué situación de pago tiene una cuenta y cómo corre el
/// vencimiento un cobro. Las fechas son días de calendario guardados como medianoche UTC.
/// </summary>
public static class VencimientoTenant
{
    public static string Situacion(DateTime? proximoPago, DateTime? finGracia, DateTime ahora)
    {
        if (proximoPago is not DateTime vence) return CteSituacionPago.SinFecha;
        if (ahora < vence.AddDays(-CtePlataforma.DiasPorVencer)) return CteSituacionPago.AlDia;
        if (ahora < vence) return CteSituacionPago.PorVencer;
        if (finGracia is DateTime gracia && ahora < gracia) return CteSituacionPago.EnGracia;
        return CteSituacionPago.Vencida;
    }

    /// <summary>Fin de gracia por defecto para un vencimiento.</summary>
    public static DateTime FinGracia(DateTime proximoPago) => proximoPago.AddDays(CtePlataforma.DiasGracia);

    /// <summary>Un período pagado hasta <paramref name="periodoHasta"/> (inclusive) vence el día siguiente.</summary>
    public static DateTime ProximoPagoTrasCobro(DateTime periodoHasta) => periodoHasta.Date.AddDays(1);

    /// <summary>Día de calendario como medianoche UTC (Npgsql solo guarda UTC en timestamptz).</summary>
    public static DateTime Dia(DateTime fecha) => DateTime.SpecifyKind(fecha.Date, DateTimeKind.Utc);
}
