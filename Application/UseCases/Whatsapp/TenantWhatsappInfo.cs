namespace Application.UseCases.Whatsapp;

/// <summary>Lo que el envío necesita saber de la cuenta (entidad de plataforma).
/// Con <see cref="WhatsappOficialPhoneNumberId"/>, la cuenta opera por la API oficial de Meta.</summary>
public sealed record TenantWhatsappInfo(
    int TenantId, string Nombre, string Estado, int? WhatsappTelefonoId, string? TerminosVersionAceptada,
    string? WhatsappOficialPhoneNumberId = null)
{
    public bool UsaOficial => WhatsappOficialPhoneNumberId is not null;
}
