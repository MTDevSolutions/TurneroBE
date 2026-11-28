using Domain.Entities;

namespace Application.Interfaces;

public interface ITurnoRepository
{
    /// <summary>Turnos de la cuenta que se cruzan con [desde, hasta), con paciente y consultorio.
    /// Incluye los cancelados (el calendario los muestra tachados).</summary>
    Task<List<Turno>> ListarRangoAsync(DateTime desdeUtc, DateTime hastaUtc, CancellationToken cancellationToken = default);

    /// <summary>Turno de la cuenta (trackeado, con paciente y consultorio); null si no existe.</summary>
    Task<Turno?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Todos los turnos del paciente (incluidos los cancelados), del más nuevo al más viejo,
    /// con paciente y consultorio. Para la ficha del paciente.</summary>
    Task<List<Turno>> ListarPorPacienteAsync(int pacienteId, CancellationToken cancellationToken = default);

    /// <summary>True si algún turno vivo de la cuenta se superpone con [inicio, fin).</summary>
    Task<bool> HaySolapamientoAsync(DateTime inicioUtc, DateTime finUtc, int? excluirId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Igual que HaySolapamientoAsync pero con la cuenta explícita (sirve sin cuenta en contexto, como en
    /// el worker de turnos fijos) y excluyendo varios turnos (los de una serie que se mueven juntos).
    /// </summary>
    Task<bool> HaySolapamientoEnCuentaAsync(int tenantId, DateTime inicioUtc, DateTime finUtc,
        IReadOnlyCollection<int> excluirIds, CancellationToken cancellationToken = default);

    /// <summary>Turnos de la serie (de la cuenta) desde la repetición indicada, inclusive, en orden.
    /// Trackeados, con paciente y consultorio.</summary>
    Task<List<Turno>> ListarDeSerieDesdeAsync(int serieTurnoId, int indiceDesde, CancellationToken cancellationToken = default);

    void Agregar(Turno turno);

    /// <summary>
    /// Turnos de TODAS las cuentas a los que les toca el recordatorio: vivos, que no empezaron, sin
    /// recordatorio encolado y que ya entraron en la ventana de horas de su cuenta (con los avisos
    /// activos). Trackeados, con paciente y consultorio. Lo usa el worker de recordatorios.
    /// </summary>
    Task<List<Turno>> ListarParaRecordatorioAsync(DateTime ahoraUtc, int maximo, CancellationToken cancellationToken = default);
}
