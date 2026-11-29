using Application.Services;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Constantes;
using Tests.Fakes;

namespace Tests.Services;

/// <summary>El worker suspende solo las cuentas activas con la gracia vencida, y como suspensión automática.</summary>
public class ProcesadorSuspensionesTests
{
    private static readonly DateTime Ahora = new(2026, 12, 15, 3, 0, 0, DateTimeKind.Utc);

    private readonly TenantRepositoryFake _repo = new();
    private readonly TenantEstadoServiceFake _estado = new();
    private readonly UnitOfWorkFake _uow = new();

    private ProcesadorSuspensiones Procesador() => new(_repo, _estado, _uow, NullLogger<ProcesadorSuspensiones>.Instance);

    private Tenant Cuenta(int id, string estado, DateTime? gracia)
        => _repo.Agregar(new Tenant { Id = id, Nombre = "X", Especialidad = "otra", Estado = estado, FechaFinGracia = gracia });

    [Fact]
    public async Task Suspende_las_activas_con_la_gracia_vencida_y_nada_mas()
    {
        var vencida = Cuenta(1, CteEstadosTenant.Activo, Ahora.AddDays(-1));
        var enGracia = Cuenta(2, CteEstadosTenant.Activo, Ahora.AddDays(1));
        var sinFecha = Cuenta(3, CteEstadosTenant.Activo, null);
        var yaSuspendida = Cuenta(4, CteEstadosTenant.Suspendido, Ahora.AddDays(-10));

        var cantidad = await Procesador().ProcesarAsync(Ahora);

        Assert.Equal(1, cantidad);
        Assert.Equal(CteEstadosTenant.Suspendido, vencida.Estado);
        Assert.True(vencida.SuspensionAutomatica);
        Assert.Equal(CtePlataforma.MotivoFaltaDePago, vencida.MotivoSuspension);
        Assert.Equal(Ahora, vencida.SuspendidoEn);
        Assert.Equal(CteEstadosTenant.Activo, enGracia.Estado);
        Assert.Equal(CteEstadosTenant.Activo, sinFecha.Estado);
        Assert.False(yaSuspendida.SuspensionAutomatica); // no se re-etiqueta una suspensión manual
        Assert.Equal([1], _estado.Invalidados);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Sin_vencidas_no_guarda()
    {
        Cuenta(1, CteEstadosTenant.Activo, Ahora.AddDays(3));

        Assert.Equal(0, await Procesador().ProcesarAsync(Ahora));
        Assert.Equal(0, _uow.Guardados);
    }
}
