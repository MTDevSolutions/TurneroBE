namespace Shared.Constantes;

/// <summary>
/// Datos del producto para la consola de superadmin (común a todas las apps de MTDev):
/// la consola los lee de <c>GET /api/plataforma/info</c> y no tiene nada propio por producto.
/// </summary>
public static class CtePlataforma
{
    public const string Producto = "Turnix";

    /// <summary>Cómo se le dice al tenant en este producto (cuenta, negocio...).</summary>
    public const string TerminoTenant = "cuenta";

    /// <summary>Días que la cuenta sigue operando después del vencimiento antes de suspenderse sola.</summary>
    public const int DiasGracia = 7;

    /// <summary>Desde cuántos días antes del vencimiento una cuenta figura "por vencer".</summary>
    public const int DiasPorVencer = 7;

    /// <summary>Motivo que deja el worker cuando suspende por falta de pago.</summary>
    public const string MotivoFaltaDePago = "Falta de pago";
}

/// <summary>Cómo está la cuenta con el pago, calculado del vencimiento (no se guarda).</summary>
public static class CteSituacionPago
{
    public const string SinFecha = "sin_fecha";
    public const string AlDia = "al_dia";
    public const string PorVencer = "por_vencer";
    public const string EnGracia = "en_gracia";
    public const string Vencida = "vencida";

    public static readonly string[] Todas = [SinFecha, AlDia, PorVencer, EnGracia, Vencida];
}
