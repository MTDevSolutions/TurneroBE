using System.Net;
using System.Text;
using Infrastructure.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Constantes;

namespace Tests.Infrastructure;

/// <summary>Lectura de las respuestas de ArgentinaDatos y Nager.Date (con el formato que publican).</summary>
public class ProveedorFeriadosTests
{
    private sealed class HandlerFake(Func<Uri, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public List<Uri> Pedidos { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Pedidos.Add(request.RequestUri!);
            return Task.FromResult(responder(request.RequestUri!));
        }
    }

    private static HttpResponseMessage Json(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static ProveedorFeriados Proveedor(HandlerFake handler)
        => new(new HttpClient(handler), NullLogger<ProveedorFeriados>.Instance);

    [Fact]
    public async Task Lee_ArgentinaDatos_con_su_tipo()
    {
        var handler = new HandlerFake(_ => Json("""
            [{"fecha":"2027-01-01","tipo":"inamovible","nombre":"Año nuevo"},
             {"fecha":"2027-06-17","tipo":"trasladable","nombre":"Paso a la Inmortalidad del General Martín Miguel de Güemes"},
             {"fecha":"2027-07-10","tipo":"puente","nombre":"Feriado con fines turísticos"}]
            """));

        var lista = await Proveedor(handler).ObtenerAsync(2027);

        Assert.NotNull(lista);
        Assert.Equal(3, lista!.Count);
        Assert.Equal(new DateOnly(2027, 6, 17), lista[1].Fecha);
        Assert.Equal(CteFeriados.Trasladable, lista[1].Tipo);
        Assert.Equal(CteFeriados.Puente, lista[2].Tipo);
        Assert.Single(handler.Pedidos);
        Assert.Equal("api.argentinadatos.com", handler.Pedidos[0].Host);
    }

    [Fact]
    public async Task Si_ArgentinaDatos_falla_usa_Nager()
    {
        var handler = new HandlerFake(uri => uri.Host == "api.argentinadatos.com"
            ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
            : Json("""[{"date":"2027-05-25","localName":"Día de la Revolución de Mayo","name":"May Revolution","countryCode":"AR","types":["Public"]}]"""));

        var lista = await Proveedor(handler).ObtenerAsync(2027);

        var f = Assert.Single(lista!);
        Assert.Equal("Día de la Revolución de Mayo", f.Nombre);
        Assert.Equal(CteFeriados.Inamovible, f.Tipo);
    }

    [Fact]
    public async Task Si_las_dos_fallan_devuelve_null()
    {
        var handler = new HandlerFake(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError));
        Assert.Null(await Proveedor(handler).ObtenerAsync(2027));
    }
}
