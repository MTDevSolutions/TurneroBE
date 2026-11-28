using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Application.Interfaces;
using Microsoft.Extensions.Logging;
using Shared.Constantes;

namespace Infrastructure.Services;

/// <summary>
/// Feriados nacionales desde ArgentinaDatos (gratis, sin clave, trae inamovibles, trasladables y puentes) y,
/// si no responde, desde Nager.Date (no distingue el tipo: todo queda como inamovible). Nunca tira: si las dos
/// fallan devuelve null y el sincronizador deja la base como está.
/// </summary>
public class ProveedorFeriados(HttpClient http, ILogger<ProveedorFeriados> logger) : IProveedorFeriados
{
    public const string UrlArgentinaDatos = "https://api.argentinadatos.com/v1/feriados/{0}";
    public const string UrlNager = "https://date.nager.at/api/v3/PublicHolidays/{0}/AR";

    public async Task<List<FeriadoExterno>?> ObtenerAsync(int anio, CancellationToken cancellationToken = default)
    {
        try
        {
            var lista = await http.GetFromJsonAsync<List<ArgentinaDatosFeriado>>(string.Format(UrlArgentinaDatos, anio), cancellationToken);
            if (lista is { Count: > 0 })
                return lista.Select(f => new FeriadoExterno(DateOnly.Parse(f.Fecha), f.Nombre.Trim(), NormalizarTipo(f.Tipo))).ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "ArgentinaDatos no respondió los feriados de {Anio}; pruebo con Nager.Date.", anio);
        }

        try
        {
            var lista = await http.GetFromJsonAsync<List<NagerFeriado>>(string.Format(UrlNager, anio), cancellationToken);
            if (lista is { Count: > 0 })
                return lista.Select(f => new FeriadoExterno(DateOnly.Parse(f.Date), f.LocalName.Trim(), CteFeriados.Inamovible)).ToList();
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Nager.Date tampoco respondió los feriados de {Anio}.", anio);
        }
        return null;
    }

    internal static string NormalizarTipo(string? tipo) => (tipo ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        CteFeriados.Trasladable => CteFeriados.Trasladable,
        CteFeriados.Puente => CteFeriados.Puente,
        _ => CteFeriados.Inamovible,
    };

    private sealed record ArgentinaDatosFeriado(
        [property: JsonPropertyName("fecha")] string Fecha,
        [property: JsonPropertyName("tipo")] string? Tipo,
        [property: JsonPropertyName("nombre")] string Nombre);

    private sealed record NagerFeriado(
        [property: JsonPropertyName("date")] string Date,
        [property: JsonPropertyName("localName")] string LocalName);
}
