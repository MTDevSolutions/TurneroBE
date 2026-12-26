using System.Security.Cryptography;
using Shared.Constantes;

namespace Application.Helpers;

/// <summary>
/// Clave temporal para alguien que suma la profesional (o cuando se la resetea). Aleatoria criptográfica,
/// sin caracteres que se confundan al dictarla (0/O, 1/l/I). La persona la cambia al entrar.
/// </summary>
public static class GeneradorClaveTemporal
{
    private const string Letras = "abcdefghijkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Numeros = "23456789";
    private const string Todos = Letras + Numeros;

    public static string Generar(int largo = CteEquipo.LargoClaveTemporal)
    {
        while (true)
        {
            var clave = RandomNumberGenerator.GetString(Todos, largo);
            // Que tenga al menos una letra y un número.
            if (clave.Any(char.IsDigit) && clave.Any(char.IsLetter))
                return clave;
        }
    }
}
