namespace Shared.DTOs.Feriado;

/// <summary>Un día sin atención en la agenda: feriado nacional o día propio de la cuenta.</summary>
public class FeriadoDto
{
    /// <summary>Id del día propio (para borrarlo); null si es feriado nacional.</summary>
    public int? Id { get; set; }
    public DateOnly Fecha { get; set; }
    public string Nombre { get; set; } = null!;

    /// <summary>inamovible | trasladable | puente | propio</summary>
    public string Tipo { get; set; } = null!;
    public bool Propio { get; set; }
}
