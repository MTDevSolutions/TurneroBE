using Application.Exceptions;
using Application.Interfaces;
using Application.Services;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Constantes;
using Shared.DTOs.Feriado;
using Tests.Fakes;

namespace Tests.Services;

/// <summary>Feriados nacionales (sincronizados de la API) y días propios sin atención de la cuenta.</summary>
public class FeriadoServiceTests
{
    private readonly FeriadoRepositoryFake _repo = new();
    private readonly UnitOfWorkFake _uow = new();

    private FeriadoService Servicio(string rol = CteRoles.Admin) => new(_repo, new TenantContextFake(1, rol: rol), _uow);

    [Fact]
    public async Task Listar_junta_feriados_nacionales_y_dias_propios_en_orden()
    {
        _repo.Feriados.Add(new Feriado { Fecha = new DateOnly(2026, 12, 8), Nombre = "Inmaculada Concepción", Tipo = CteFeriados.Inamovible });
        _repo.Propios.Add(new DiaNoLaborable { Id = 3, Fecha = new DateOnly(2026, 12, 7), Motivo = "Puente propio" });
        _repo.Feriados.Add(new Feriado { Fecha = new DateOnly(2027, 1, 1), Nombre = "Año nuevo", Tipo = CteFeriados.Inamovible });

        var lista = await Servicio().ListarAsync(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31));

        Assert.Equal(2, lista.Count);
        Assert.True(lista[0].Propio);
        Assert.Equal(3, lista[0].Id);
        Assert.Equal(CteFeriados.Propio, lista[0].Tipo);
        Assert.False(lista[1].Propio);
        Assert.Null(lista[1].Id);
    }

    [Fact]
    public async Task Rango_invalido_da_400()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().ListarAsync(new DateOnly(2026, 12, 2), new DateOnly(2026, 12, 1)));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Agregar_un_dia_propio_y_repetirlo_da_409()
    {
        var dia = await Servicio().AgregarPropioAsync(new DiaNoLaborableGuardarDto { Fecha = new DateOnly(2027, 1, 15), Motivo = "  Vacaciones " });

        Assert.Equal("Vacaciones", dia.Nombre);
        Assert.True(dia.Propio);
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Servicio().AgregarPropioAsync(new DiaNoLaborableGuardarDto { Fecha = new DateOnly(2027, 1, 15), Motivo = "Otra" }));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Solo_el_titular_marca_o_quita_dias()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio(rol: "secretaria")
            .AgregarPropioAsync(new DiaNoLaborableGuardarDto { Fecha = new DateOnly(2027, 1, 15), Motivo = "Vacaciones" }));
        Assert.Equal(403, ex.StatusCode);
        Assert.Empty(_repo.Propios);
    }

    [Fact]
    public async Task Quitar_un_dia_propio()
    {
        _repo.Propios.Add(new DiaNoLaborable { Id = 1, Fecha = new DateOnly(2027, 1, 15), Motivo = "Vacaciones" });

        await Servicio().QuitarPropioAsync(1);

        Assert.Empty(_repo.Propios);
        Assert.Equal(1, _uow.Guardados);
    }

    private sealed class ProveedorFake(List<FeriadoExterno>? feriados) : IProveedorFeriados
    {
        public Task<List<FeriadoExterno>?> ObtenerAsync(int anio, CancellationToken cancellationToken = default)
            => Task.FromResult(feriados);
    }

    private SincronizadorFeriados Sincronizador(List<FeriadoExterno>? externos)
        => new(new ProveedorFake(externos), _repo, _uow, NullLogger<SincronizadorFeriados>.Instance);

    [Fact]
    public async Task Sincronizar_agrega_corrige_y_quita()
    {
        _repo.Feriados.Add(new Feriado { Fecha = new DateOnly(2027, 1, 1), Nombre = "Año nuevo", Tipo = CteFeriados.Inamovible });
        _repo.Feriados.Add(new Feriado { Fecha = new DateOnly(2027, 3, 24), Nombre = "Memoria", Tipo = CteFeriados.Trasladable });
        _repo.Feriados.Add(new Feriado { Fecha = new DateOnly(2027, 5, 26), Nombre = "Puente que se cayó", Tipo = CteFeriados.Puente });

        var cambios = await Sincronizador([
            new(new DateOnly(2027, 1, 1), "Año nuevo", CteFeriados.Inamovible),
            new(new DateOnly(2027, 3, 24), "Memoria", CteFeriados.Inamovible),
            new(new DateOnly(2027, 5, 25), "Revolución de Mayo", CteFeriados.Inamovible),
        ]).SincronizarAsync(2027, CancellationToken.None);

        Assert.Equal(3, cambios); // corrige Memoria, agrega 25/5, quita el puente
        Assert.Equal(3, _repo.Feriados.Count);
        Assert.Equal(CteFeriados.Inamovible, _repo.Feriados.Single(f => f.Nombre == "Memoria").Tipo);
        Assert.DoesNotContain(_repo.Feriados, f => f.Tipo == CteFeriados.Puente);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Si_la_api_no_responde_no_borra_nada()
    {
        _repo.Feriados.Add(new Feriado { Fecha = new DateOnly(2027, 1, 1), Nombre = "Año nuevo", Tipo = CteFeriados.Inamovible });

        var cambios = await Sincronizador(null).SincronizarAsync(2027, CancellationToken.None);

        Assert.Null(cambios);
        Assert.Single(_repo.Feriados);
        Assert.Equal(0, _uow.Guardados);
    }

    [Fact]
    public async Task Sin_cambios_no_guarda()
    {
        _repo.Feriados.Add(new Feriado { Fecha = new DateOnly(2027, 1, 1), Nombre = "Año nuevo", Tipo = CteFeriados.Inamovible });

        var cambios = await Sincronizador([new(new DateOnly(2027, 1, 1), "Año nuevo", CteFeriados.Inamovible)])
            .SincronizarAsync(2027, CancellationToken.None);

        Assert.Equal(0, cambios);
        Assert.Equal(0, _uow.Guardados);
    }
}
