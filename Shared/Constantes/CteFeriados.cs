namespace Shared.Constantes;

public static class CteFeriados
{
    public const string Inamovible = "inamovible";
    public const string Trasladable = "trasladable";
    public const string Puente = "puente";
    /// <summary>Tipo de un día propio de la cuenta (no viene de la API).</summary>
    public const string Propio = "propio";

    public const int MaxMotivo = 100;

    /// <summary>Tope del rango que pide la agenda (como el de turnos, con margen).</summary>
    public const int MaxDiasRango = 400;
}
