using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Application.Helpers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shared.Constantes;
using Web.Helpers;

namespace Tests.Web;

/// <summary>
/// Seguridad de TUR-2: el token de "elegir cuenta" no tiene tenant_id, y antes de TUR-2 todo token sin
/// tenant_id era de superadmin. Estos tests arman tokens reales con <see cref="JwtTokenGenerator"/> y
/// los evalúan contra las mismas policies que usa la API (<see cref="PoliticasAutorizacion"/>).
/// </summary>
public class PoliticasAutorizacionTests
{
    private const string PolicyPorDefecto = "(por defecto)";

    private static readonly JwtTokenGenerator Generador = new(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JwtSettings:Key"] = "clave-de-prueba-de-al-menos-32-caracteres!!",
            ["JwtSettings:Issuer"] = "test",
            ["JwtSettings:Audience"] = "test",
        })
        .Build());

    private static readonly IAuthorizationService Autorizacion = new ServiceCollection()
        .AddLogging()
        .AddAuthorization(PoliticasAutorizacion.Configurar)
        .BuildServiceProvider()
        .GetRequiredService<IAuthorizationService>();

    private static ClaimsPrincipal Principal(string token)
        => new(new ClaimsIdentity(new JwtSecurityTokenHandler().ReadJwtToken(token).Claims, "Bearer"));

    private static async Task<bool> Pasa(string token, string policy)
    {
        var usuario = Principal(token);
        if (policy != PolicyPorDefecto)
            return (await Autorizacion.AuthorizeAsync(usuario, null, policy)).Succeeded;

        var opciones = new AuthorizationOptions();
        PoliticasAutorizacion.Configurar(opciones);
        return (await Autorizacion.AuthorizeAsync(usuario, null, opciones.DefaultPolicy)).Succeeded;
    }

    private static string TokenSeleccion() => Generador.GenerarTokenSeleccion(3, "ana@x.com", "Ana");
    private static string TokenCuenta() => Generador.GenerarTokenCuenta(10, 3, "ana@x.com", "Ana", tenantId: 7, rol: "secretaria");
    private static string TokenSuperadmin() => Generador.GenerarTokenSuperadmin(1, "admin@x.com", "Admin");

    [Theory]
    [InlineData(CteSeguridad.PolicySuperadmin, false)]
    [InlineData(CteSeguridad.PolicyTenant, false)]
    [InlineData(PolicyPorDefecto, false)]
    [InlineData(CteSeguridad.PolicyAcceso, true)]
    public async Task El_token_de_elegir_cuenta_solo_abre_el_selector(string policy, bool esperado)
        => Assert.Equal(esperado, await Pasa(TokenSeleccion(), policy));

    [Theory]
    [InlineData(CteSeguridad.PolicySuperadmin, false)]
    [InlineData(CteSeguridad.PolicyTenant, true)]
    [InlineData(PolicyPorDefecto, true)]
    [InlineData(CteSeguridad.PolicyAcceso, true)]
    public async Task El_token_de_una_cuenta_no_entra_a_la_consola_de_superadmin(string policy, bool esperado)
        => Assert.Equal(esperado, await Pasa(TokenCuenta(), policy));

    [Theory]
    [InlineData(CteSeguridad.PolicySuperadmin, true)]
    [InlineData(CteSeguridad.PolicyTenant, false)]
    [InlineData(PolicyPorDefecto, true)]
    [InlineData(CteSeguridad.PolicyAcceso, false)]
    public async Task El_token_de_superadmin_no_elige_cuentas_ni_opera_agendas(string policy, bool esperado)
        => Assert.Equal(esperado, await Pasa(TokenSuperadmin(), policy));

    // ---------- TUR-3: lo que es solo del titular ----------

    [Theory]
    [InlineData("admin", true)]
    [InlineData("secretaria", false)]
    public async Task Solo_el_titular_pasa_AdminCuenta(string rol, bool esperado)
        => Assert.Equal(esperado, await Pasa(Generador.GenerarTokenCuenta(10, 3, "ana@x.com", "Ana", tenantId: 7, rol: rol), CteSeguridad.PolicyAdminCuenta));

    [Fact]
    public async Task Ni_el_superadmin_ni_el_token_de_elegir_cuenta_pasan_AdminCuenta()
    {
        Assert.False(await Pasa(TokenSuperadmin(), CteSeguridad.PolicyAdminCuenta));
        Assert.False(await Pasa(TokenSeleccion(), CteSeguridad.PolicyAdminCuenta));
    }

    [Fact]
    public void El_token_de_elegir_cuenta_no_tiene_cuenta_ni_rol_ni_es_de_plataforma()
    {
        var claims = new JwtSecurityTokenHandler().ReadJwtToken(TokenSeleccion()).Claims.ToList();

        Assert.Equal(CteSeguridad.TipoAccesoSeleccion, claims.Single(c => c.Type == CteSeguridad.ClaimTipoAcceso).Value);
        Assert.DoesNotContain(claims, c => c.Type == CteSeguridad.ClaimTenantId);
        Assert.DoesNotContain(claims, c => c.Type == CteSeguridad.ClaimRol);
        Assert.Equal("3", claims.Single(c => c.Type == CteSeguridad.ClaimAccesoId).Value);
    }

    [Fact]
    public void El_token_de_elegir_cuenta_dura_10_minutos()
    {
        var token = new JwtSecurityTokenHandler().ReadJwtToken(TokenSeleccion());

        Assert.InRange(token.ValidTo - token.ValidFrom, TimeSpan.FromMinutes(9.9), TimeSpan.FromMinutes(10.1));
    }
}
