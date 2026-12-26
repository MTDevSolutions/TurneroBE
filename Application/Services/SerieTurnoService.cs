using Application.Exceptions;
using Application.Helpers;
using Application.Interfaces;
using Application.UseCases.Security_Context;
using Application.UseCases.Turnos;
using Domain.Entities;
using Shared.Constantes;
using Shared.DTOs.Turno;

namespace Application.Services;

/// <summary>
/// Turnos fijos. Cada repetición es un turno común: tiene su recordatorio y su Sí/No, y un "No" cancela
/// solo esa fecha. Al paciente le llega un único aviso por la serie (no uno por cada fecha) al crearla,
/// al cambiarle el horario y al darla de baja. Las fechas que se superponen con otro turno se saltean y
/// se informan; el resto de la serie sigue.
/// </summary>
public class SerieTurnoService(
    ISerieTurnoRepository series,
    ITurnoRepository turnos,
    IPacienteRepository pacientes,
    ISucursalRepository sucursales,
    IConfiguracionRepository configuracion,
    IAvisoTurnoService avisos,
    IMensajeWhatsappRepository mensajes,
    GeneradorSerieTurno generador,
    RegistroHistorialTurno registro,
    ITenantContext tenantContext,
    IUnitOfWork uow,
    TimeProvider reloj) : ISerieTurnoService
{
    private const string MotivoDescarte = "El turno fijo cambió.";

    public async Task<SerieTurnoResultadoDto> CrearAsync(SerieTurnoCrearDto dto, CancellationToken cancellationToken = default)
    {
        if (!CteSeriesTurno.IntervalosSemanas.Contains(dto.IntervaloSemanas))
            throw AppException.Validacion("La frecuencia tiene que ser semanal o cada 2 semanas.");
        if (dto.HastaFecha is not null && dto.CantidadSesiones is not null)
            throw AppException.Validacion("Elegí hasta qué fecha o cuántas sesiones, no las dos.");
        if (dto.CantidadSesiones is < 2 or > CteSeriesTurno.MaxSesiones)
            throw AppException.Validacion($"La cantidad de sesiones tiene que estar entre 2 y {CteSeriesTurno.MaxSesiones}.");

        var paciente = await pacientes.GetByIdAsync(dto.PacienteId, cancellationToken)
            ?? throw AppException.Validacion("El paciente no existe.");
        if (!paciente.Activo)
            throw AppException.Validacion("El paciente está desactivado.");

        var sucursal = await TurnoService.ResolverConsultorioAsync(sucursales, dto.SucursalId, cancellationToken);
        var duracion = dto.DuracionMinutos
            ?? (await configuracion.ObtenerAsync(cancellationToken))?.DuracionTurnoMinutos
            ?? new Configuracion().DuracionTurnoMinutos;

        var ahora = reloj.GetUtcNow().UtcDateTime;
        var noAntesDe = ahora - TurnoService.ToleranciaPasado;
        var inicio = dto.Inicio.UtcDateTime;
        if (inicio < noAntesDe)
            throw AppException.Validacion("No se puede dar un turno en el pasado.");

        if (dto.HastaFecha is DateOnly hasta)
        {
            var primerDia = DateOnly.FromDateTime(HoraArgentina.ALocal(inicio));
            if (hasta <= primerDia)
                throw AppException.Validacion("La fecha de fin tiene que ser posterior al primer turno.");
            if (hasta > primerDia.AddDays(CteSeriesTurno.MaxDiasHasta))
                throw AppException.Validacion("Un turno fijo con fecha de fin puede durar hasta un año.");
        }

        // El primer turno es el horario que eligió la profesional: si choca, se avisa como en un turno suelto.
        var tenantId = TenantId();
        if (await turnos.HaySolapamientoEnCuentaAsync(tenantId, inicio, inicio.AddMinutes(duracion), [], cancellationToken))
            throw AppException.Conflicto(TurnoService.MensajeSolapamiento);

        var serie = new SerieTurno
        {
            PacienteId = paciente.Id,
            Paciente = paciente,
            SucursalId = sucursal.Id,
            Sucursal = sucursal,
            InicioBase = inicio,
            DuracionMinutos = duracion,
            IntervaloSemanas = dto.IntervaloSemanas,
            HastaFecha = dto.HastaFecha,
            CantidadSesiones = dto.CantidadSesiones,
            Activa = true,
            SaltearFeriados = dto.SaltearFeriados,
            Notas = Limpiar(dto.Notas),
            FechaAlta = ahora,
        };
        series.Agregar(serie);

        // Con fin: todas las fechas ya (así se informan todas las superposiciones). Sin fin: una ventana.
        DateTime? limite = CalendarioSerie.TieneFin(serie) ? null : ahora.AddDays(7 * CteSeriesTurno.SemanasAnticipacion);
        var superpuestas = new List<DateTime>();
        var enFeriado = new List<DateTime>();
        var creados = await generador.GenerarAsync(serie, tenantId, ahora, noAntesDe, limite, superpuestas, cancellationToken, enFeriado);
        if (creados.Count == 0)
            throw AppException.Validacion("Todas las fechas caen en días sin atención: no quedó ningún turno para agendar.");

        var frecuencia = serie.IntervaloSemanas == 1 ? "semanal" : "cada 2 semanas";
        foreach (var t in creados)
        {
            t.CreadoPorUsuarioId = registro.UsuarioActual;
            registro.Creado(t, CteHistorialTurno.OrigenUsuario, $"turno fijo {frecuencia}");
        }

        await avisos.EncolarAsync(creados[0], CteMensajesWhatsapp.TipoAvisoSerie, cancellationToken);

        await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.TurnoSinSolapamiento, TurnoService.MensajeSolapamiento, cancellationToken);
        var resultado = Resultado(serie, creados, superpuestas);
        resultado.FechasEnFeriado = enFeriado.Select(AOffset).ToList();
        return resultado;
    }

    public async Task<SerieTurnoResultadoDto> EditarDesdeAsync(int turnoId, SerieTurnoEditarDto dto, CancellationToken cancellationToken = default)
    {
        var (turno, serie) = await ObtenerDeSerieAsync(turnoId, cancellationToken);
        if (!MaquinaEstadosTurno.EsEditable(turno.Estado))
            throw AppException.Conflicto($"Un turno {turno.Estado} no se puede modificar.");

        var ahora = reloj.GetUtcNow().UtcDateTime;
        var inicio = dto.Inicio.UtcDateTime;
        if (inicio < ahora - TurnoService.ToleranciaPasado)
            throw AppException.Validacion("No se puede dar un turno en el pasado.");

        var sucursal = await TurnoService.ResolverConsultorioAsync(sucursales, dto.SucursalId, cancellationToken);
        var indice = turno.SerieIndice!.Value;

        serie.InicioBase = CalendarioSerie.BaseParaQue(indice, inicio, serie.IntervaloSemanas);
        serie.DuracionMinutos = dto.DuracionMinutos ?? serie.DuracionMinutos;
        serie.SucursalId = sucursal.Id;
        serie.Sucursal = sucursal;
        serie.Notas = Limpiar(dto.Notas);
        CalendarioSerie.ActualizarProxima(serie);

        // Se mueven el turno elegido y los siguientes que siguen vivos y no empezaron. Los pasados, los
        // cancelados (ej. el paciente dijo que no) y los que se movieron solos (ya no son de la serie) quedan.
        var vivos = (await turnos.ListarDeSerieDesdeAsync(serie.Id, indice, cancellationToken))
            .Where(t => MaquinaEstadosTurno.EsEditable(t.Estado) && (t.Id == turno.Id || t.Inicio > ahora))
            .ToList();
        var propios = vivos.Select(t => t.Id).ToList();
        var tenantId = TenantId();

        var movidos = new List<Turno>();
        var superpuestas = new List<DateTime>();
        Turno? primeroConOtroHorario = null;
        foreach (var t in vivos)
        {
            var nuevoInicio = CalendarioSerie.InicioDe(serie, t.SerieIndice!.Value);
            var nuevoFin = nuevoInicio.AddMinutes(serie.DuracionMinutos);
            var inicioAntes = t.Inicio;
            var finAntes = t.Fin;
            var estadoAntes = t.Estado;
            var sucursalAntes = t.Sucursal?.Nombre;
            var sucursalIdAntes = t.SucursalId;

            if (await turnos.HaySolapamientoEnCuentaAsync(tenantId, nuevoInicio, nuevoFin, propios, cancellationToken))
            {
                if (t.Id == turno.Id)
                    throw AppException.Conflicto(TurnoService.MensajeSolapamiento);

                // Esa fecha ya está ocupada por otro turno: se cancela sin avisarle al paciente (el aviso
                // de la serie le dice el horario nuevo) y se informa para que la profesional la resuelva.
                t.Estado = CteEstadosTurno.Cancelado;
                t.CanceladoPor = CteEstadosTurno.CanceladoPorProfesional;
                t.MotivoCancelacion = CteSeriesTurno.MotivoSuperposicion;
                registro.Estado(t, estadoAntes, CteHistorialTurno.OrigenUsuario, "al cambiar el turno fijo");
                await mensajes.DescartarPendientesDelTurnoAsync(t.Id, MotivoDescarte, cancellationToken);
                superpuestas.Add(nuevoInicio);
                continue;
            }

            if (nuevoInicio != t.Inicio)
            {
                // La confirmación era para el horario anterior.
                t.Estado = CteEstadosTurno.Pendiente;
                t.RecordatorioEncoladoEn = null;
                if (primeroConOtroHorario is null)
                    primeroConOtroHorario = t;
                else
                    await mensajes.DescartarPendientesDelTurnoAsync(t.Id, MotivoDescarte, cancellationToken);
            }

            t.Inicio = nuevoInicio;
            t.Fin = nuevoFin;
            t.SucursalId = sucursal.Id;
            t.Sucursal = sucursal;
            t.Notas = serie.Notas;
            movidos.Add(t);

            var extra = t.Estado != estadoAntes
                ? $"turno fijo, este y los siguientes · vuelve a {RegistroHistorialTurno.Nombre(t.Estado)}"
                : "turno fijo, este y los siguientes";
            if (t.Inicio != inicioAntes || t.Fin != finAntes)
                registro.Movido(t, inicioAntes, finAntes, CteHistorialTurno.OrigenUsuario, extra);
            else if (t.SucursalId != sucursalIdAntes)
                registro.Editado(t, $"consultorio: {sucursalAntes} → {sucursal.Nombre} · turno fijo, este y los siguientes",
                    CteHistorialTurno.OrigenUsuario);
        }

        if (primeroConOtroHorario is not null)
            await avisos.EncolarAsync(primeroConOtroHorario, CteMensajesWhatsapp.TipoSerieReprogramada, cancellationToken);

        await uow.GuardarTraduciendoDuplicadoAsync(CteIndices.TurnoSinSolapamiento, TurnoService.MensajeSolapamiento, cancellationToken);
        return Resultado(serie, movidos, superpuestas);
    }

    public async Task<SerieTurnoResultadoDto> TerminarDesdeAsync(int turnoId, SerieTurnoTerminarDto dto, CancellationToken cancellationToken = default)
    {
        var (turno, serie) = await ObtenerDeSerieAsync(turnoId, cancellationToken);
        var ahora = reloj.GetUtcNow().UtcDateTime;
        var motivo = Limpiar(dto.Motivo);

        var cancelados = (await turnos.ListarDeSerieDesdeAsync(serie.Id, turno.SerieIndice!.Value, cancellationToken))
            .Where(t => MaquinaEstadosTurno.EsEditable(t.Estado) && t.Inicio > ahora)
            .ToList();

        // Un solo aviso por la baja (el del primer turno cancelado), no uno por cada fecha.
        foreach (var t in cancelados)
        {
            var estadoAntes = t.Estado;
            t.Estado = CteEstadosTurno.Cancelado;
            t.CanceladoPor = CteEstadosTurno.CanceladoPorProfesional;
            t.MotivoCancelacion = motivo;
            registro.Estado(t, estadoAntes, CteHistorialTurno.OrigenUsuario, "se terminó el turno fijo");
            if (t != cancelados[0])
                await mensajes.DescartarPendientesDelTurnoAsync(t.Id, MotivoDescarte, cancellationToken);
        }
        if (cancelados.Count > 0)
            await avisos.EncolarAsync(cancelados[0], CteMensajesWhatsapp.TipoSerieTerminada, cancellationToken);

        serie.Activa = false;
        serie.ProximoInicio = null;
        serie.FechaBaja = ahora;

        await uow.GuardarAsync(cancellationToken);
        return Resultado(serie, cancelados, []);
    }

    private async Task<(Turno Turno, SerieTurno Serie)> ObtenerDeSerieAsync(int turnoId, CancellationToken cancellationToken)
    {
        var turno = await turnos.GetByIdAsync(turnoId, cancellationToken) ?? throw AppException.RegistroNoExiste();
        if (turno.SerieTurnoId is not int serieId || turno.SerieIndice is null)
            throw AppException.Conflicto("Este turno no es parte de un turno fijo.");
        var serie = await series.GetByIdAsync(serieId, cancellationToken) ?? throw AppException.RegistroNoExiste();
        return (turno, serie);
    }

    private int TenantId() => tenantContext.TenantId
        ?? throw AppException.SinPermiso("Se necesita una cuenta para manejar turnos fijos.");

    private static string? Limpiar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();

    private static SerieTurnoResultadoDto Resultado(SerieTurno serie, List<Turno> lista, List<DateTime> superpuestas) => new()
    {
        SerieTurnoId = serie.Id,
        Turnos = lista.Select(t => TurnoService.Mapear(t)).ToList(),
        FechasSuperpuestas = superpuestas.Select(AOffset).ToList(),
    };

    private static DateTimeOffset AOffset(DateTime utc) => new(DateTime.SpecifyKind(utc, DateTimeKind.Utc));
}
