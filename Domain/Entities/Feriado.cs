namespace Domain.Entities;

/// <summary>
/// Feriado nacional de Argentina. Entidad de plataforma (sin tenant): es igual para todas las cuentas.
/// Se baja una vez por día de ArgentinaDatos (o Nager.Date de respaldo) para el año actual y el siguiente.
/// </summary>
public class Feriado
{
    public int Id { get; set; }
    public DateOnly Fecha { get; set; }
    public string Nombre { get; set; } = null!;

    /// <summary>inamovible | trasladable | puente (ver CteFeriados).</summary>
    public string Tipo { get; set; } = null!;
}
