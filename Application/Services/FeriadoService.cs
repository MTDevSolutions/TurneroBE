using Application.Exceptions;
using Application.Interfaces;
using Application.UseCases.Security_Context;
using Domain.Entities;
using Shared.Constantes;
using Shared.DTOs.Feriado;

namespace Application.Services;

/// <summary>
/// Días sin atención de la agenda: los feriados nacionales (iguales para todas las cuentas) más los días
/// propios que marca la profesional. Solo el titular (rol admin) agrega o quita días propios.
/// </summary>
public class FeriadoService(
    IFeriadoRepository feriados,
    ITenantContext tenantContext,
    IUnitOfWork uow) : IFeriadoService
{
    public async Task<List<FeriadoDto>> ListarAsync(DateOnly desde, DateOnly hasta, CancellationToken cancellationToken = default)
    {
        if (hasta < desde)
            throw AppException.Validacion("El rango de fechas es inválido.");
        if (hasta.DayNumber - desde.DayNumber > CteFeriados.MaxDiasRango)
            throw AppException.Validacion($"El rango no puede superar los {CteFeriados.MaxDiasRango} días.");

        var nacionales = await feriados.ListarRangoAsync(desde, hasta, cancellationToken);
        var propios = await feriados.ListarPropiosAsync(desde, hasta, cancellationToken);

        return nacionales.Select(f => new FeriadoDto { Fecha = f.Fecha, Nombre = f.Nombre, Tipo = f.Tipo })
            .Concat(propios.Select(Mapear))
            .OrderBy(f => f.Fecha).ThenBy(f => f.Propio)
            .ToList();
    }

    public async Task<FeriadoDto> AgregarPropioAsync(DiaNoLaborableGuardarDto dto, CancellationToken cancellationToken = default)
    {
        ExigirTitular();
        var motivo = (dto.Motivo ?? string.Empty).Trim();
        if (motivo.Length == 0)
            throw AppException.Validacion("Contanos el motivo (por ejemplo, Vacaciones).");
        if (motivo.Length > CteFeriados.MaxMotivo)
            throw AppException.Validacion($"El motivo puede tener hasta {CteFeriados.MaxMotivo} caracteres.");
        if (await feriados.ExistePropioAsync(dto.Fecha, cancellationToken))
            throw AppException.Conflicto("Ese día ya está marcado.");

        var dia = new DiaNoLaborable { Fecha = dto.Fecha, Motivo = motivo };
        feriados.AgregarPropio(dia);
        await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.DiaNoLaborableFecha, "Ese día ya está marcado.", cancellationToken);
        return Mapear(dia);
    }

    public async Task QuitarPropioAsync(int id, CancellationToken cancellationToken = default)
    {
        ExigirTitular();
        var dia = await feriados.GetPropioAsync(id, cancellationToken) ?? throw AppException.RegistroNoExiste();
        feriados.QuitarPropio(dia);
        await uow.GuardarAsync(cancellationToken);
    }

    private void ExigirTitular()
    {
        if (tenantContext.Rol != CteRoles.Admin)
            throw AppException.SinPermiso("Solo el titular de la cuenta puede marcar días sin atención.");
    }

    private static FeriadoDto Mapear(DiaNoLaborable d) => new()
    {
        Id = d.Id,
        Fecha = d.Fecha,
        Nombre = d.Motivo,
        Tipo = CteFeriados.Propio,
        Propio = true,
    };
}
