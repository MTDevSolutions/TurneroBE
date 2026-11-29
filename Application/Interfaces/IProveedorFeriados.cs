namespace Application.Interfaces;

/// <summary>Fuente externa de feriados nacionales (ArgentinaDatos, con Nager.Date de respaldo).</summary>
public interface IProveedorFeriados
{
    /// <summary>Feriados del año, o null si ninguna fuente respondió (no hay que borrar lo que ya está).</summary>
    Task<List<FeriadoExterno>?> ObtenerAsync(int anio, CancellationToken cancellationToken = default);
}

public sealed record FeriadoExterno(DateOnly Fecha, string Nombre, string Tipo);
