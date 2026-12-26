using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Shared.Constantes;
using Tests.Fakes;
using Web.Middleware;

namespace Tests.Middleware;

/// <summary>
/// TUR-3: desactivar a alguien del equipo vale enseguida, no cuando vence su token.
/// </summary>
public class UsuarioActivoMiddlewareTests
{
    private static async Task<(int Status, bool Paso, string Body)> EjecutarAsync(
        bool habilitado, int? tenantId = 7, bool esSuperadmin = false, int usuarioId = 10)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = "/api/turnos";
        context.Response.Body = new MemoryStream();

        var paso = false;
        var middleware = new UsuarioActivoMiddleware(_ => { paso = true; return Task.CompletedTask; });

        await middleware.Invoke(context,
            new TenantContextFake(tenantId, esSuperadmin),
            new SecurityContextServiceFake(usuarioId),
            new UsuarioEstadoServiceFake(habilitado));

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        return (context.Response.StatusCode, paso, body);
    }

    [Fact]
    public async Task Un_usuario_desactivado_recibe_403_con_codigo()
    {
        var (status, paso, body) = await EjecutarAsync(habilitado: false);

        Assert.Equal(403, status);
        Assert.False(paso);
        Assert.Equal(CteSeguridad.CodigoUsuarioInactivo, JsonDocument.Parse(body).RootElement.GetProperty("data").GetString());
    }

    [Fact]
    public async Task Un_usuario_habilitado_pasa()
        => Assert.True((await EjecutarAsync(habilitado: true)).Paso);

    [Theory]
    [InlineData(null, false, 0)]  // anónimo
    [InlineData(null, false, 3)]  // token de elegir cuenta (sin tenant)
    [InlineData(null, true, 1)]   // superadmin
    public async Task Sin_token_de_cuenta_no_se_chequea(int? tenantId, bool esSuperadmin, int usuarioId)
        => Assert.True((await EjecutarAsync(habilitado: false, tenantId, esSuperadmin, usuarioId)).Paso);
}
