namespace Shared.Constantes;

/// <summary>Estados de una persona en el equipo de la cuenta (TUR-3), tal como los ve la profesional.</summary>
public static class CteEquipo
{
    public const string Activa = "activa";
    public const string Desactivada = "desactivada";

    /// <summary>Ya tenía usuario en Turnix: queda pendiente hasta que acepte la invitación.</summary>
    public const string Invitacion = "invitacion";

    /// <summary>Largo de la clave temporal que se genera al sumar a alguien nuevo o al resetearla.</summary>
    public const int LargoClaveTemporal = 10;
}
