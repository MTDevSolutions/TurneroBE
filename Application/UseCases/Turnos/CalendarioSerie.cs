using Application.Helpers;
using Domain.Entities;

namespace Application.UseCases.Turnos;

/// <summary>
/// Cuándo cae cada repetición de un turno fijo. Se cuenta en hora de Argentina (mismo día de la semana y
/// misma hora local) y recién después se pasa a UTC, así un cambio de huso no corre los turnos.
/// </summary>
public static class CalendarioSerie
{
    public static DateTime InicioDe(SerieTurno serie, int indice)
        => HoraArgentina.AUtc(HoraArgentina.ALocal(serie.InicioBase).AddDays(7 * serie.IntervaloSemanas * indice));

    /// <summary>InicioBase tal que la repetición <paramref name="indice"/> caiga en <paramref name="inicioUtc"/>.</summary>
    public static DateTime BaseParaQue(int indice, DateTime inicioUtc, int intervaloSemanas)
        => HoraArgentina.AUtc(HoraArgentina.ALocal(inicioUtc).AddDays(-7 * intervaloSemanas * indice));

    /// <summary>True si la repetición todavía entra en la serie (cantidad de sesiones y fecha de fin).</summary>
    public static bool EstaDentro(SerieTurno serie, int indice)
    {
        if (serie.CantidadSesiones is int cantidad && indice >= cantidad)
            return false;
        if (serie.HastaFecha is DateOnly hasta
            && DateOnly.FromDateTime(HoraArgentina.ALocal(InicioDe(serie, indice))) > hasta)
            return false;
        return true;
    }

    public static bool TieneFin(SerieTurno serie) => serie.CantidadSesiones is not null || serie.HastaFecha is not null;

    /// <summary>Recalcula la próxima repetición por generar (o desactiva la serie si ya no quedan).</summary>
    public static void ActualizarProxima(SerieTurno serie)
    {
        if (serie.Activa && EstaDentro(serie, serie.ProximoIndice))
        {
            serie.ProximoInicio = InicioDe(serie, serie.ProximoIndice);
            return;
        }
        serie.Activa = false;
        serie.ProximoInicio = null;
    }
}
