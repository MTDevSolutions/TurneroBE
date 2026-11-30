namespace Shared.Constantes;

/// <summary>
/// Planes de suscripción del producto. <c>Tenant.Plan</c> guarda la clave. Precio null = a definir.
/// </summary>
public static class CtePlanes
{
    public sealed record Definicion(string Clave, string Nombre, decimal? PrecioMensual);

    public const string Piloto = "piloto";
    public const string Mensual = "mensual";

    public static readonly IReadOnlyList<Definicion> Todos =
    [
        new(Piloto, "Piloto (sin cargo)", 0m),
        new(Mensual, "Mensual", null),
    ];

    public static Definicion? Buscar(string? clave)
        => Todos.FirstOrDefault(p => p.Clave == clave);
}
