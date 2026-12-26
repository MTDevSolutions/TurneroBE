using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Shared.Constantes;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace Application.Helpers;

/// <summary>
/// Genera tokens JWT (HS256), uno por tipo de acceso (claim tipo_acceso):
/// <list type="bullet">
/// <item>cuenta (<c>tenant</c>): tenant_id + rol + acceso_id;</item>
/// <item>elegir cuenta (<c>seleccion</c>): solo acceso_id, corto, abre únicamente el selector (TUR-2);</item>
/// <item>superadmin (<c>plataforma</c>): sin tenant_id.</item>
/// </list>
/// Cada uno tiene su método y su tipo explícito: un token sin tenant_id NO es de superadmin por defecto
/// (antes sí, y el de elegir cuenta habría entrado a la consola de plataforma).
/// </summary>
public class JwtTokenGenerator(IConfiguration configuration)
{
    public int MinutosCuenta => configuration.GetValue("JwtSettings:ExpirationInMinutes", 120);

    /// <summary>Token de una cuenta. El NameIdentifier es el Usuario de esa cuenta (autor de turnos, notas, historial).</summary>
    public string GenerarTokenCuenta(int usuarioId, int accesoId, string email, string nombre, int tenantId, string rol)
        => Crear(
        [
            new(ClaimTypes.NameIdentifier, usuarioId.ToString()),
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Email, email),
            new("NombreApellido", nombre),
            new(CteSeguridad.ClaimTipoAcceso, CteSeguridad.TipoAccesoTenant),
            new(CteSeguridad.ClaimTenantId, tenantId.ToString()),
            new(CteSeguridad.ClaimRol, rol),
            new(CteSeguridad.ClaimAccesoId, accesoId.ToString()),
        ], MinutosCuenta);

    /// <summary>Token de elegir cuenta: sin tenant ni rol, y sin usuario (NameIdentifier 0).</summary>
    public string GenerarTokenSeleccion(int accesoId, string email, string nombre)
        => Crear(
        [
            new(ClaimTypes.NameIdentifier, "0"),
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Email, email),
            new("NombreApellido", nombre),
            new(CteSeguridad.ClaimTipoAcceso, CteSeguridad.TipoAccesoSeleccion),
            new(CteSeguridad.ClaimAccesoId, accesoId.ToString()),
        ], CteSeguridad.MinutosSeleccion);

    public string GenerarTokenSuperadmin(int superadminId, string email, string nombre)
        => Crear(
        [
            new(ClaimTypes.NameIdentifier, superadminId.ToString()),
            new(ClaimTypes.Name, email),
            new(ClaimTypes.Email, email),
            new("NombreApellido", nombre),
            new(CteSeguridad.ClaimTipoAcceso, CteSeguridad.TipoAccesoPlataforma),
        ], MinutosCuenta);

    private string Crear(List<Claim> claims, int minutos)
    {
        var secretKey = configuration["JwtSettings:Key"]
            ?? throw new InvalidOperationException("JwtSettings:Key no configurada.");
        var credentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)), SecurityAlgorithms.HmacSha256);

        var now = DateTime.UtcNow;
        var handler = new JwtSecurityTokenHandler();
        var token = handler.CreateToken(new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            NotBefore = now,
            IssuedAt = now,
            Expires = now.AddMinutes(minutos),
            SigningCredentials = credentials,
            Issuer = configuration["JwtSettings:Issuer"],
            Audience = configuration["JwtSettings:Audience"]
        });
        return handler.WriteToken(token);
    }
}
