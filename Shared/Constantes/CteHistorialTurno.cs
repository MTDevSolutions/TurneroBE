namespace Shared.Constantes;

/// <summary>Origen y acción de cada fila del historial de un turno.</summary>
public static class CteHistorialTurno
{
    // --- Quién ---
    /// <summary>Una persona de la cuenta (la profesional o, más adelante, la secretaria).</summary>
    public const string OrigenUsuario = "usuario";
    /// <summary>El paciente, respondiendo por WhatsApp.</summary>
    public const string OrigenPaciente = "paciente";
    /// <summary>Un proceso automático (ej. el que suma las fechas de los turnos fijos).</summary>
    public const string OrigenSistema = "sistema";

    // --- Qué ---
    public const string Creado = "creado";
    public const string Movido = "movido";
    public const string Estado = "estado";
    public const string Editado = "editado";
    public const string Cancelado = "cancelado";

    public const int MaxDetalle = 500;
}
