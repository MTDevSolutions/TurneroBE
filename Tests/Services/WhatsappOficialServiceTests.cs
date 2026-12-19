using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Application.Exceptions;
using Application.Interfaces;
using Application.Services;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shared.Constantes;
using Shared.DTOs.Whatsapp;
using Shared.Settings;
using Tests.Fakes;

namespace Tests.Services;

/// <summary>
/// Canal oficial: la cuenta conecta su número con el alta de Meta, Wabix Oficial avisa y desde ahí
/// los Sí/No (escritos o con botón) entran por el mismo flujo que el gateway.
/// </summary>
public class WhatsappOficialServiceTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 19, 12, 0, 0, TimeSpan.Zero);
    private const string Secreto = "firma-secreta";

    private readonly TenantRepositoryFake _tenants = new();
    private readonly WhatsappOficialFake _oficial = new();
    private readonly RespuestasFake _respuestas = new();
    private readonly UnitOfWorkFake _uow = new();
    private readonly Tenant _cuenta;

    public WhatsappOficialServiceTests()
    {
        _cuenta = _tenants.Agregar(new Tenant { Id = 1, Nombre = "Lic. Uno", Especialidad = "psicologia", Estado = "activo", TerminosVersionAceptada = CteTerminos.VersionVigente });
        _tenants.Agregar(new Tenant { Id = 2, Nombre = "Lic. Dos", Especialidad = "psicologia", Estado = "activo", WhatsappOficialPhoneNumberId = "PN-DOS" });
    }

    private WhatsappOficialService Servicio(string? rol = CteRoles.Admin) => new(
        new TenantContextFake(1, rol: rol), _tenants, _oficial, _respuestas, _uow,
        Options.Create(new WhatsappOficialSettings { WebhookSecret = Secreto }), new RelojFake(Ahora),
        NullLogger<WhatsappOficialService>.Instance);

    private static WebhookOficialDto Evento(string json) => JsonSerializer.Deserialize<WebhookOficialDto>(json)!;

    [Fact]
    public async Task Conectar_devuelve_el_link_con_la_cuenta_como_referencia()
    {
        var link = await Servicio().ConectarAsync();

        Assert.Equal("https://wa.example.com/signup/abc", link.Url);
        Assert.Equal("1", Assert.Single(_oficial.Links));
    }

    [Fact]
    public async Task Conectar_solo_lo_hace_el_titular()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio(rol: "secretaria").ConectarAsync());
        Assert.Equal(403, ex.StatusCode);
        Assert.Empty(_oficial.Links);
    }

    [Fact]
    public async Task Conectar_sin_canal_configurado_da_conflicto()
    {
        _oficial.ConfiguradoFake = false;
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().ConectarAsync());
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Alta_terminada_guarda_el_numero_y_crea_las_plantillas()
    {
        await Servicio().ProcesarEventoAsync(Evento("""
            {"type":"account_connected","external_ref":"1","phone_number_id":"PN1","display_phone_number":"+54 9 353 400-0000"}
            """));

        Assert.Equal("PN1", _cuenta.WhatsappOficialPhoneNumberId);
        Assert.Equal("+54 9 353 400-0000", _cuenta.WhatsappOficialNumero);
        Assert.Equal(Ahora.UtcDateTime, _cuenta.WhatsappOficialConectadoEn);
        Assert.Equal(CtePlantillasMeta.Todas.Select(p => p.Nombre), _oficial.PlantillasCreadas.Select(p => p.Nombre));
        Assert.All(_oficial.PlantillasCreadas, p => Assert.Equal("PN1", p.PhoneNumberId));
    }

    [Fact]
    public async Task Alta_con_un_numero_de_otra_cuenta_no_se_asigna()
    {
        await Servicio().ProcesarEventoAsync(Evento("""
            {"type":"account_connected","external_ref":"1","phone_number_id":"PN-DOS"}
            """));

        Assert.Null(_cuenta.WhatsappOficialPhoneNumberId);
        Assert.Empty(_oficial.PlantillasCreadas);
    }

    [Fact]
    public async Task Boton_si_llega_como_si_a_la_cuenta_duenia_del_numero()
    {
        await Servicio().ProcesarEventoAsync(Evento("""
            {"type":"message","phone_number_id":"PN-DOS","contact":{"wa_id":"5491123456789"},
             "message":{"id":"wamid.A","from":"5491123456789","timestamp":"1766145600","type":"button",
                        "button":{"payload":"SI","text":"Sí, voy"}}}
            """));

        var r = Assert.Single(_respuestas.Recibidas);
        Assert.Equal((2, "wamid.A", "5491123456789", "sí"), (r.TenantId, r.Id, r.Numero, r.Texto));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1766145600).UtcDateTime, r.RecibidoEn);
    }

    [Fact]
    public async Task Mensaje_a_un_numero_desconocido_se_ignora()
    {
        await Servicio().ProcesarEventoAsync(Evento("""
            {"type":"message","phone_number_id":"PN-X","message":{"id":"wamid.B","from":"549","type":"text","text":{"body":"si"}}}
            """));

        Assert.Empty(_respuestas.Recibidas);
    }

    [Theory]
    [InlineData("""{"type":"text","text":{"body":"Sí, voy"}}""", "Sí, voy")]
    [InlineData("""{"type":"button","button":{"payload":"NO","text":"No puedo"}}""", "no")]
    [InlineData("""{"type":"button","button":{"payload":"otro","text":"No puedo ir"}}""", "No puedo ir")]
    [InlineData("""{"type":"interactive","interactive":{"button_reply":{"id":"x","title":"Sí"}}}""", "Sí")]
    [InlineData("""{"type":"audio","audio":{"id":"1"}}""", "")]
    public void Texto_del_mensaje_segun_el_tipo(string json, string esperado)
        => Assert.Equal(esperado, WhatsappOficialService.TextoDelMensaje(JsonDocument.Parse(json).RootElement));

    [Fact]
    public void Firma_valida_solo_con_el_hmac_del_body()
    {
        var cuerpo = Encoding.UTF8.GetBytes("""{"type":"status"}""");
        var firma = "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(Secreto), cuerpo));

        Assert.True(Servicio().FirmaValida(cuerpo, firma));
        Assert.False(Servicio().FirmaValida(cuerpo, firma.Replace('a', 'b')));
        Assert.False(Servicio().FirmaValida(cuerpo, null));
        Assert.False(Servicio().FirmaValida(Encoding.UTF8.GetBytes("{}"), firma));
    }

    [Fact]
    public async Task Desconectar_limpia_el_numero_y_avisa_a_wabix_oficial()
    {
        _cuenta.WhatsappOficialPhoneNumberId = "PN1";
        _cuenta.WhatsappOficialNumero = "+54 9 353";

        await Servicio().DesconectarAsync();

        Assert.Null(_cuenta.WhatsappOficialPhoneNumberId);
        Assert.Null(_cuenta.WhatsappOficialNumero);
        Assert.Equal("PN1", Assert.Single(_oficial.Bajas));
        Assert.Equal(1, _uow.Guardados);
    }

    private sealed class RespuestasFake : IRespuestaWhatsappService
    {
        public List<(int TenantId, string Id, string? Numero, string? Texto, DateTime RecibidoEn)> Recibidas { get; } = [];

        public bool SecretoValido(string? secreto) => false;

        public Task ProcesarAsync(WebhookEntranteDto mensaje, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ProcesarOficialAsync(int tenantId, string metaMensajeId, string? numero, string? texto, DateTime recibidoEn, CancellationToken cancellationToken = default)
        {
            Recibidas.Add((tenantId, metaMensajeId, numero, texto, recibidoEn));
            return Task.CompletedTask;
        }
    }
}
