using Application.Interfaces;
using Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Application.Services;

/// <summary>
/// Copia los feriados nacionales del año a la base: agrega los nuevos, corrige nombre y tipo, y quita los
/// que ya no están (el gobierno a veces mueve un trasladable o agrega un puente). Si la fuente no responde
/// no toca nada. Separado del BackgroundService para poder probarlo sin host.
/// </summary>
public class SincronizadorFeriados(
    IProveedorFeriados proveedor,
    IFeriadoRepository feriados,
    IUnitOfWork uow,
    ILogger<SincronizadorFeriados> logger)
{
    /// <summary>Devuelve cuántos cambios hizo, o null si no pudo bajar los feriados.</summary>
    public async Task<int?> SincronizarAsync(int anio, CancellationToken cancellationToken)
    {
        var externos = await proveedor.ObtenerAsync(anio, cancellationToken);
        if (externos is null || externos.Count == 0)
        {
            logger.LogWarning("No se pudieron bajar los feriados de {Anio}.", anio);
            return null;
        }

        var actuales = await feriados.ListarAnioAsync(anio, cancellationToken);
        var porClave = actuales.ToDictionary(f => (f.Fecha, f.Nombre));
        var vigentes = externos
            .Where(e => e.Fecha.Year == anio)
            .DistinctBy(e => (e.Fecha, e.Nombre))
            .ToList();

        var cambios = 0;
        foreach (var e in vigentes)
        {
            if (porClave.Remove((e.Fecha, e.Nombre), out var existente))
            {
                if (existente.Tipo != e.Tipo) { existente.Tipo = e.Tipo; cambios++; }
                continue;
            }
            feriados.Agregar(new Feriado { Fecha = e.Fecha, Nombre = e.Nombre, Tipo = e.Tipo });
            cambios++;
        }
        foreach (var sobrante in porClave.Values)
        {
            feriados.Quitar(sobrante);
            cambios++;
        }

        if (cambios > 0)
            await uow.GuardarAsync(cancellationToken);
        return cambios;
    }
}
