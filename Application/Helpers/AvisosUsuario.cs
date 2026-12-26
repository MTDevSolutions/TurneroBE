using Application.Exceptions;
using Domain.Entities;
using Shared.Constantes;

namespace Application.Helpers;

/// <summary>
/// Celular y "recibe avisos" de una persona en una cuenta (TUR-5). Lo usan Equipo (el titular edita a otros) y
/// Mi perfil (cada uno el suyo), con la misma regla: el titular que recibe avisos necesita el celular, porque
/// sin eso nadie se entera de que un paciente canceló. Una secretaria sin celular simplemente no los recibe.
/// </summary>
public static class AvisosUsuario
{
    public static string? NormalizarCelular(string? celular)
    {
        if (string.IsNullOrWhiteSpace(celular))
            return null;
        return TelefonoWhatsappHelper.Normalizar(celular)
            ?? throw AppException.Validacion("El celular no es válido. Cargalo con código de área, sin 0 ni 15 (ej. 11 2345-6789).");
    }

    public static void Aplicar(Usuario usuario, string? celular, bool recibeAvisos)
    {
        var normalizado = NormalizarCelular(celular);
        if (normalizado is null && recibeAvisos && usuario.Rol == CteRoles.Admin)
            throw AppException.Validacion("Para recibir los avisos de cancelación hace falta el celular.");
        usuario.Celular = normalizado;
        usuario.RecibeAvisosWhatsapp = recibeAvisos;
    }
}
