namespace Shared.DTOs.Turno;

/// <summary>Un cambio del turno, para la ficha.</summary>
public class HistorialTurnoDto
{
    public long Id { get; set; }

    /// <summary>UTC.</summary>
    public DateTimeOffset Fecha { get; set; }

    /// <summary>usuario | paciente | sistema.</summary>
    public string Origen { get; set; } = null!;

    /// <summary>creado | movido | estado | editado | cancelado.</summary>
    public string Accion { get; set; } = null!;

    public string? Detalle { get; set; }

    /// <summary>Nombre de quien lo hizo cuando fue una persona de la cuenta.</summary>
    public string? UsuarioNombre { get; set; }
}
