using Application.Exceptions;
using Application.Interfaces;
using Application.UseCases.Security_Context;
using Application.UseCases.Turnos;
using Domain.Entities;
using Shared.Constantes;
using Shared.DTOs.Turno;

namespace Application.Services;

/// <summary>
/// Agenda de la cuenta. Reglas: no se cargan turnos en el pasado, dos turnos vivos no se
/// superponen, y cambiar la hora de inicio de un turno lo vuelve a "pendiente" (la confirmación era para
/// el horario anterior). Cada alta, cambio de horario o cancelación encola el aviso al paciente
/// en la misma transacción.
/// </summary>
public class TurnoService(
    ITurnoRepository turnos,
    IPacienteRepository pacientes,
    ISucursalRepository sucursales,
    IConfiguracionRepository configuracion,
    IAvisoTurnoService avisos,
    INotaConsultaRepository notas,
    IHistorialTurnoRepository historial,
    RegistroHistorialTurno registro,
    ITenantContext tenantContext,
    IUnitOfWork uow,
    TimeProvider reloj) : ITurnoService
{
    /// <summary>Las notas de consulta son solo del titular: a la secretaria ni la cantidad le llega (TUR-3).</summary>
    private bool VeNotas => tenantContext.Rol == CteRoles.Admin;

    /// <summary>Tope del rango del calendario: alcanza para una vista mensual con bordes.</summary>
    public const int MaxDiasRango = 62;

    /// <summary>Margen para cargar un turno que "acaba de empezar" sin que lo rechace por pasado.</summary>
    internal static readonly TimeSpan ToleranciaPasado = TimeSpan.FromMinutes(5);

    internal const string MensajeSolapamiento = "Ese horario se superpone con otro turno.";

    public async Task<List<TurnoDto>> ListarAsync(DateTimeOffset desde, DateTimeOffset hasta, CancellationToken cancellationToken = default)
    {
        if (hasta <= desde)
            throw AppException.Validacion("El rango de fechas es inválido.");
        if ((hasta - desde).TotalDays > MaxDiasRango)
            throw AppException.Validacion($"El rango no puede superar los {MaxDiasRango} días.");

        var lista = await turnos.ListarRangoAsync(desde.UtcDateTime, hasta.UtcDateTime, cancellationToken);
        if (!VeNotas)
            return lista.Select(t => Mapear(t, null)).ToList();
        var cantidades = await notas.ContarPorTurnoAsync(lista.Select(t => t.Id).ToList(), cancellationToken);
        return lista.Select(t => Mapear(t, cantidades.GetValueOrDefault(t.Id))).ToList();
    }

    public async Task<TurnoDto> ObtenerAsync(int id, CancellationToken cancellationToken = default)
        => await MapearConNotasAsync(await ObtenerEntidadAsync(id, cancellationToken), cancellationToken);

    public async Task<TurnoDto> CrearAsync(TurnoGuardarDto dto, CancellationToken cancellationToken = default)
    {
        var turno = new Turno
        {
            Estado = CteEstadosTurno.Pendiente,
            FechaAlta = reloj.GetUtcNow().UtcDateTime,
            CreadoPorUsuarioId = registro.UsuarioActual
        };

        await AplicarAsync(turno, dto, cancellationToken);
        turnos.Agregar(turno);
        registro.Creado(turno, CteHistorialTurno.OrigenUsuario);
        await avisos.EncolarAsync(turno, CteMensajesWhatsapp.TipoAviso, cancellationToken);

        await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.TurnoSinSolapamiento, MensajeSolapamiento, cancellationToken);
        return Mapear(turno, VeNotas ? 0 : null);
    }

    public async Task<TurnoDto> ReprogramarAsync(int id, TurnoGuardarDto dto, CancellationToken cancellationToken = default)
    {
        var turno = await ObtenerEntidadAsync(id, cancellationToken);
        if (!MaquinaEstadosTurno.EsEditable(turno.Estado))
            throw AppException.Conflicto($"Un turno {turno.Estado} no se puede modificar.");

        var inicioAnterior = turno.Inicio;
        var finAnterior = turno.Fin;
        var pacienteAnterior = turno.PacienteId;
        var pacienteNombreAnterior = NombrePaciente(turno);
        var sucursalAnterior = turno.Sucursal?.Nombre;
        var sucursalIdAnterior = turno.SucursalId;
        var notasAnteriores = turno.Notas;
        var estadoAnterior = turno.Estado;
        var eraDeSerie = turno.SerieTurnoId is not null;
        await AplicarAsync(turno, dto, cancellationToken);

        // "Solo este": un turno fijo que se mueve de horario (o pasa a otro paciente) sale de la serie,
        // así cambiar después el horario de la serie no lo vuelve a mover.
        if (turno.SerieTurnoId is not null && (turno.Inicio != inicioAnterior || turno.PacienteId != pacienteAnterior))
        {
            turno.SerieTurnoId = null;
            turno.SerieTurno = null;
            turno.SerieIndice = null;
        }

        // Otro paciente: para él es un turno nuevo. Se pide confirmar de cero con el aviso de alta.
        if (turno.PacienteId != pacienteAnterior)
        {
            turno.Estado = CteEstadosTurno.Pendiente;
            turno.RecordatorioEncoladoEn = null;
            await avisos.EncolarAsync(turno, CteMensajesWhatsapp.TipoAviso, cancellationToken);
        }
        // Si cambia la hora de inicio, la confirmación era para el horario anterior: vuelve a
        // pendiente y se le pide al paciente que confirme de nuevo. Solo estirar o acortar el
        // turno no le cambia nada al paciente.
        else if (turno.Inicio != inicioAnterior)
        {
            turno.Estado = CteEstadosTurno.Pendiente;
            // El recordatorio era del horario anterior: con el nuevo vuelve a tocar.
            turno.RecordatorioEncoladoEn = null;
            await avisos.EncolarAsync(turno, CteMensajesWhatsapp.TipoReprogramado, cancellationToken);
        }

        // Historial: el cambio de horario por un lado y el resto (paciente, consultorio, notas) en una fila.
        var extras = new List<string>();
        if (turno.Estado != estadoAnterior) extras.Add($"vuelve a {RegistroHistorialTurno.Nombre(turno.Estado)}");
        if (eraDeSerie && turno.SerieTurnoId is null) extras.Add("sale del turno fijo");
        var extra = extras.Count > 0 ? string.Join(" · ", extras) : null;

        var cambios = new List<string>();
        if (turno.PacienteId != pacienteAnterior) cambios.Add($"paciente: {pacienteNombreAnterior} → {NombrePaciente(turno)}");
        if (turno.SucursalId != sucursalIdAnterior) cambios.Add($"consultorio: {sucursalAnterior} → {turno.Sucursal.Nombre}");
        if (turno.Notas != notasAnteriores) cambios.Add("cambió las notas del turno");

        var horarioCambio = turno.Inicio != inicioAnterior || turno.Fin != finAnterior;
        if (horarioCambio)
            registro.Movido(turno, inicioAnterior, finAnterior, CteHistorialTurno.OrigenUsuario, extra);
        if (cambios.Count > 0)
            registro.Editado(turno, horarioCambio || extra is null ? string.Join(" · ", cambios) : $"{string.Join(" · ", cambios)} · {extra}",
                CteHistorialTurno.OrigenUsuario);

        await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.TurnoSinSolapamiento, MensajeSolapamiento, cancellationToken);
        return Mapear(turno, VeNotas ? 0 : null);
    }

    public async Task<TurnoDto> CambiarEstadoAsync(int id, TurnoEstadoDto dto, CancellationToken cancellationToken = default)
    {
        var hacia = (dto.Estado ?? string.Empty).Trim().ToLowerInvariant();
        if (!MaquinaEstadosTurno.EsEstadoConocido(hacia))
            throw AppException.Validacion("Estado de turno desconocido.");

        var turno = await ObtenerEntidadAsync(id, cancellationToken);
        if (turno.Estado == hacia)
            return await MapearConNotasAsync(turno, cancellationToken);

        if (!MaquinaEstadosTurno.EsTransicionValida(turno.Estado, hacia))
            throw AppException.Conflicto($"Un turno {turno.Estado} no puede pasar a {hacia}.");

        if (MaquinaEstadosTurno.RequiereTurnoEmpezado(hacia) && turno.Inicio > reloj.GetUtcNow().UtcDateTime)
            throw AppException.Conflicto($"Un turno que todavía no empezó no puede marcarse como {hacia}.");

        var estadoAnterior = turno.Estado;
        turno.Estado = hacia;
        if (hacia == CteEstadosTurno.Cancelado)
        {
            turno.CanceladoPor = CteEstadosTurno.CanceladoPorProfesional;
            turno.MotivoCancelacion = string.IsNullOrWhiteSpace(dto.Motivo) ? null : dto.Motivo.Trim();
            await avisos.EncolarAsync(turno, CteMensajesWhatsapp.TipoCancelado, cancellationToken);
        }
        registro.Estado(turno, estadoAnterior, CteHistorialTurno.OrigenUsuario);

        await uow.GuardarAsync(cancellationToken);
        return await MapearConNotasAsync(turno, cancellationToken);
    }

    public async Task<List<HistorialTurnoDto>> HistorialAsync(int id, CancellationToken cancellationToken = default)
    {
        await ObtenerEntidadAsync(id, cancellationToken); // 404 si no es de la cuenta
        var filas = await historial.ListarPorTurnoAsync(id, cancellationToken);
        return filas.Select(h => new HistorialTurnoDto
        {
            Id = h.Id,
            Fecha = new DateTimeOffset(DateTime.SpecifyKind(h.Fecha, DateTimeKind.Utc)),
            Origen = h.Origen,
            Accion = h.Accion,
            Detalle = h.Detalle,
            UsuarioNombre = h.Usuario?.Acceso?.Nombre
        }).ToList();
    }

    private static string NombrePaciente(Turno t) => t.Paciente is null ? $"#{t.PacienteId}" : $"{t.Paciente.Nombre} {t.Paciente.Apellido}";

    // Solo un turno atendido puede tener notas; igual se cuentan siempre para no depender de eso.
    private async Task<TurnoDto> MapearConNotasAsync(Turno turno, CancellationToken cancellationToken)
    {
        if (!VeNotas)
            return Mapear(turno, null);
        var cantidades = await notas.ContarPorTurnoAsync([turno.Id], cancellationToken);
        return Mapear(turno, cantidades.GetValueOrDefault(turno.Id));
    }

    private async Task<Turno> ObtenerEntidadAsync(int id, CancellationToken cancellationToken)
        => await turnos.GetByIdAsync(id, cancellationToken) ?? throw AppException.RegistroNoExiste();

    /// <summary>Valida y aplica paciente, consultorio, horario y notas (alta y reprogramación).</summary>
    private async Task AplicarAsync(Turno turno, TurnoGuardarDto dto, CancellationToken cancellationToken)
    {
        var paciente = await pacientes.GetByIdAsync(dto.PacienteId, cancellationToken)
            ?? throw AppException.Validacion("El paciente no existe.");
        if (!paciente.Activo && paciente.Id != turno.PacienteId)
            throw AppException.Validacion("El paciente está desactivado.");

        var sucursal = await ResolverConsultorioAsync(sucursales, dto.SucursalId, cancellationToken);

        var duracion = dto.DuracionMinutos
            ?? (await configuracion.ObtenerAsync(cancellationToken))?.DuracionTurnoMinutos
            ?? new Configuracion().DuracionTurnoMinutos;

        var inicio = dto.Inicio.UtcDateTime;
        var fin = inicio.AddMinutes(duracion);

        var horarioCambia = inicio != turno.Inicio || fin != turno.Fin;
        if (horarioCambia && inicio < reloj.GetUtcNow().UtcDateTime - ToleranciaPasado)
            throw AppException.Validacion("No se puede dar un turno en el pasado.");

        if (horarioCambia && await turnos.HaySolapamientoAsync(inicio, fin, turno.Id == 0 ? null : turno.Id, cancellationToken))
            throw AppException.Conflicto(MensajeSolapamiento);

        turno.PacienteId = paciente.Id;
        turno.Paciente = paciente;
        turno.SucursalId = sucursal.Id;
        turno.Sucursal = sucursal;
        turno.Inicio = inicio;
        turno.Fin = fin;
        turno.Notas = string.IsNullOrWhiteSpace(dto.Notas) ? null : dto.Notas.Trim();
    }

    // Sin consultorio explícito se usa el único activo; con varios, hay que elegir.
    internal static async Task<Sucursal> ResolverConsultorioAsync(ISucursalRepository sucursales, int? sucursalId, CancellationToken cancellationToken)
    {
        if (sucursalId is int id)
            return await sucursales.GetActivaAsync(id, cancellationToken)
                ?? throw AppException.Validacion("El consultorio no existe o está inactivo.");

        var activas = await sucursales.ListarActivasAsync(cancellationToken);
        return activas.Count switch
        {
            1 => activas[0],
            0 => throw AppException.Conflicto("La cuenta no tiene consultorios activos."),
            _ => throw AppException.Validacion("Elegí el consultorio del turno.")
        };
    }

    internal static TurnoDto Mapear(Turno t, int? cantidadNotas = 0) => new()
    {
        Id = t.Id,
        PacienteId = t.PacienteId,
        PacienteNombre = $"{t.Paciente.Nombre} {t.Paciente.Apellido}",
        PacienteCelular = t.Paciente.Celular,
        SucursalId = t.SucursalId,
        SucursalNombre = t.Sucursal.Nombre,
        Inicio = new DateTimeOffset(DateTime.SpecifyKind(t.Inicio, DateTimeKind.Utc)),
        Fin = new DateTimeOffset(DateTime.SpecifyKind(t.Fin, DateTimeKind.Utc)),
        Estado = t.Estado,
        CanceladoPor = t.CanceladoPor,
        MotivoCancelacion = t.MotivoCancelacion,
        Notas = t.Notas,
        CantidadNotas = cantidadNotas,
        SerieTurnoId = t.SerieTurnoId ?? t.SerieTurno?.Id,
        SerieIntervaloSemanas = t.SerieTurno?.IntervaloSemanas
    };
}
