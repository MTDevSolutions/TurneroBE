using Application.Helpers;
using Application.Interfaces;
using Application.UseCases.Turnos;
using Domain.Entities;
using Shared.Constantes;

namespace Application.Services;

/// <summary>
/// Crea los turnos de las próximas repeticiones de una serie. Una fecha que se superpone con otro turno
/// vivo no se agenda: se saltea (y se informa) y la serie sigue. Lo usan el alta del turno fijo y el
/// worker que corre la ventana de las series sin fin, por eso trabaja con la cuenta explícita.
/// </summary>
public class GeneradorSerieTurno(ITurnoRepository turnos, IFeriadoRepository feriados)
{
    /// <param name="noAntesDe">Una repetición que empieza antes de esto ya pasó: se saltea sin informarla.</param>
    /// <param name="limite">Genera las repeticiones que empiezan antes de este instante. Null = hasta el fin
    /// de la serie (solo para series con fin).</param>
    /// <param name="superpuestas">Acá se agregan los inicios que se salteron por superposición.</param>
    /// <param name="enFeriado">Acá se agregan los inicios que caen en un día sin atención (salteados o no,
    /// según <see cref="SerieTurno.SaltearFeriados"/>). Null = no hace falta informarlos.</param>
    public async Task<List<Turno>> GenerarAsync(SerieTurno serie, int tenantId, DateTime ahora, DateTime noAntesDe,
        DateTime? limite, List<DateTime> superpuestas, CancellationToken cancellationToken = default,
        List<DateTime>? enFeriado = null)
    {
        var diasSinAtencion = await DiasSinAtencionAsync(serie, tenantId, cancellationToken);

        if (limite is null && !CalendarioSerie.TieneFin(serie))
            throw new ArgumentException("Una serie sin fin necesita un límite para generar.", nameof(limite));

        var creados = new List<Turno>();
        while (serie.Activa && CalendarioSerie.EstaDentro(serie, serie.ProximoIndice))
        {
            var indice = serie.ProximoIndice;
            var inicio = CalendarioSerie.InicioDe(serie, indice);
            if (inicio >= limite)
                break;

            serie.ProximoIndice++;
            if (inicio < noAntesDe)
                continue;

            if (diasSinAtencion.Contains(DateOnly.FromDateTime(HoraArgentina.ALocal(inicio))))
            {
                enFeriado?.Add(inicio);
                if (serie.SaltearFeriados)
                    continue;
            }

            var fin = inicio.AddMinutes(serie.DuracionMinutos);
            if (await turnos.HaySolapamientoEnCuentaAsync(tenantId, inicio, fin, [], cancellationToken))
            {
                superpuestas.Add(inicio);
                continue;
            }

            var turno = new Turno
            {
                TenantId = tenantId, // el worker no tiene cuenta en contexto
                PacienteId = serie.PacienteId,
                Paciente = serie.Paciente,
                SucursalId = serie.SucursalId,
                Sucursal = serie.Sucursal,
                Inicio = inicio,
                Fin = fin,
                Estado = CteEstadosTurno.Pendiente,
                Notas = serie.Notas,
                FechaAlta = ahora,
                SerieTurno = serie,
                SerieTurnoId = serie.Id == 0 ? null : serie.Id,
                SerieIndice = indice,
            };
            turnos.Agregar(turno);
            creados.Add(turno);
        }

        CalendarioSerie.ActualizarProxima(serie);
        return creados;
    }

    // Feriados nacionales más los días propios de la cuenta, desde la próxima repetición hasta el tope de una serie.
    private async Task<HashSet<DateOnly>> DiasSinAtencionAsync(SerieTurno serie, int tenantId, CancellationToken cancellationToken)
    {
        var desde = DateOnly.FromDateTime(HoraArgentina.ALocal(CalendarioSerie.InicioDe(serie, serie.ProximoIndice)));
        var hasta = desde.AddDays(CteSeriesTurno.MaxDiasHasta + 7 * CteSeriesTurno.SemanasAnticipacion);
        var nacionales = await feriados.ListarRangoAsync(desde, hasta, cancellationToken);
        var propios = await feriados.FechasPropiasDeCuentaAsync(tenantId, desde, hasta, cancellationToken);
        return nacionales.Select(f => f.Fecha).Concat(propios).ToHashSet();
    }
}
