using Domain.Entities;

namespace Application.Interfaces;

public interface IFeriadoRepository
{
    /// <summary>Feriados nacionales del año (trackeados, para sincronizarlos).</summary>
    Task<List<Feriado>> ListarAnioAsync(int anio, CancellationToken cancellationToken = default);
    void Agregar(Feriado feriado);
    void Quitar(Feriado feriado);

    /// <summary>Feriados nacionales entre dos fechas, inclusive.</summary>
    Task<List<Feriado>> ListarRangoAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default);

    /// <summary>Días propios de la cuenta entre dos fechas, inclusive.</summary>
    Task<List<DiaNoLaborable>> ListarPropiosAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default);

    /// <summary>Días propios de una cuenta explícita (para el worker de turnos fijos, sin cuenta en contexto).</summary>
    Task<List<DateOnly>> FechasPropiasDeCuentaAsync(int tenantId, DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default);

    Task<DiaNoLaborable?> GetPropioAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> ExistePropioAsync(DateOnly fecha, CancellationToken cancellationToken = default);
    void AgregarPropio(DiaNoLaborable dia);
    void QuitarPropio(DiaNoLaborable dia);
}
