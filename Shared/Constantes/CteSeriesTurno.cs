namespace Shared.Constantes;

/// <summary>Límites de los turnos fijos (series de turnos).</summary>
public static class CteSeriesTurno
{
    /// <summary>Intervalos permitidos: todas las semanas o cada 2.</summary>
    public static readonly IReadOnlySet<int> IntervalosSemanas = new HashSet<int> { 1, 2 };

    /// <summary>Una serie sin fin tiene generadas las repeticiones de estas próximas semanas.</summary>
    public const int SemanasAnticipacion = 8;

    /// <summary>Tope de una serie con fin: un año de repeticiones como máximo.</summary>
    public const int MaxSesiones = 52;
    public const int MaxDiasHasta = 366;

    /// <summary>Series que extiende una pasada del worker.</summary>
    public const int MaxPorPasada = 50;

    /// <summary>Motivo de las repeticiones que se cancelan solas al cambiar el horario fijo.</summary>
    public const string MotivoSuperposicion = "Se superponía con otro turno al cambiar el horario fijo.";
}
