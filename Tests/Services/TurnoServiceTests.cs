using Application.Exceptions;
using Application.Services;
using Domain.Entities;
using Shared.Constantes;
using Shared.DTOs.Turno;
using Tests.Fakes;

namespace Tests.Services;

/// <summary>
/// Reglas de la agenda: sin turnos en el pasado, sin superposiciones entre turnos vivos, y un turno
/// movido de horario vuelve a pendiente porque la confirmación del paciente era para el anterior.
/// </summary>
public class TurnoServiceTests
{
    // "Ahora" = 1/12/2026 12:00 UTC (09:00 en Argentina).
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Ar = TimeSpan.FromHours(-3);

    private readonly TurnoRepositoryFake _turnos = new();
    private readonly PacienteRepositoryFake _pacientes = new();
    private readonly SucursalRepositoryFake _sucursales = new();
    private readonly ConfiguracionRepositoryFake _config = new(new Configuracion { DuracionTurnoMinutos = 45 });
    private readonly UnitOfWorkFake _uow = new();
    private readonly AvisoTurnoServiceFake _avisos = new();
    private readonly RelojFake _reloj = new(Ahora);
    private readonly Paciente _ana;
    private readonly Sucursal _palermo;

    public TurnoServiceTests()
    {
        _ana = _pacientes.Agregar("Ana", "Ruiz", "5491123456789");
        _palermo = _sucursales.Agregar("Palermo");
    }

    private readonly NotaConsultaRepositoryFake _notas = new();

    private readonly HistorialTurnoRepositoryFake _historial = new();

    private TurnoService Servicio(string rol = "admin") => new(_turnos, _pacientes, _sucursales, _config, _avisos, _notas, _historial,
        new RegistroHistorialTurno(_historial, new SecurityContextServiceFake(10), _reloj), new TenantContextFake(1, rol: rol), _uow, _reloj);

    private TurnoGuardarDto Dto(int hora, int minuto = 0, int? duracion = null, int? sucursalId = null, int dia = 2) => new()
    {
        PacienteId = _ana.Id,
        SucursalId = sucursalId,
        Inicio = new DateTimeOffset(2026, 12, dia, hora, minuto, 0, Ar),
        DuracionMinutos = duracion
    };

    [Fact]
    public async Task Crear_usa_la_duracion_de_la_configuracion_y_queda_pendiente()
    {
        var turno = await Servicio().CrearAsync(Dto(15));

        Assert.Equal(CteEstadosTurno.Pendiente, turno.Estado);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 18, 0, 0, TimeSpan.Zero), turno.Inicio); // guardado en UTC
        Assert.Equal(TimeSpan.FromMinutes(45), turno.Fin - turno.Inicio);
        Assert.Equal("Ana Ruiz", turno.PacienteNombre);
        Assert.Equal("Palermo", turno.SucursalNombre); // único consultorio: se elige solo
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Crear_en_el_pasado_da_400()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CrearAsync(Dto(8, dia: 1))); // 08:00 AR < 09:00 AR

        Assert.Equal(400, ex.StatusCode);
        Assert.Empty(_turnos.Turnos);
    }

    [Fact]
    public async Task Crear_superpuesto_con_otro_turno_da_409()
    {
        await Servicio().CrearAsync(Dto(15));

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CrearAsync(Dto(15, 30)));

        Assert.Equal(409, ex.StatusCode);
        Assert.Single(_turnos.Turnos);
    }

    [Fact]
    public async Task Turnos_pegados_no_se_superponen()
    {
        await Servicio().CrearAsync(Dto(15, duracion: 60));

        await Servicio().CrearAsync(Dto(16)); // empieza justo cuando termina el anterior

        Assert.Equal(2, _turnos.Turnos.Count);
    }

    [Fact]
    public async Task Un_turno_cancelado_libera_el_horario()
    {
        var primero = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(primero.Id, new TurnoEstadoDto { Estado = "cancelado" });

        await Servicio().CrearAsync(Dto(15));

        Assert.Equal(2, _turnos.Turnos.Count);
    }

    [Fact]
    public async Task La_carrera_de_dos_turnos_superpuestos_tambien_da_409()
    {
        _uow.ProximoDuplicadoEnIndice = CteIndices.TurnoSinSolapamiento;

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CrearAsync(Dto(15)));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Con_varios_consultorios_hay_que_elegir()
    {
        _sucursales.Agregar("Belgrano");

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CrearAsync(Dto(15)));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Consultorio_inactivo_da_400()
    {
        var cerrado = _sucursales.Agregar("Cerrado", activa: false);

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CrearAsync(Dto(15, sucursalId: cerrado.Id)));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Paciente_desactivado_no_recibe_turnos_nuevos()
    {
        _ana.Activo = false;

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CrearAsync(Dto(15)));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Reprogramar_vuelve_a_pendiente_un_turno_confirmado()
    {
        var turno = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = "confirmado" });

        var movido = await Servicio().ReprogramarAsync(turno.Id, Dto(17));

        Assert.Equal(CteEstadosTurno.Pendiente, movido.Estado);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 20, 0, 0, TimeSpan.Zero), movido.Inicio);
    }

    [Fact]
    public async Task Editar_solo_las_notas_no_pierde_la_confirmacion()
    {
        var turno = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = "confirmado" });

        var dto = Dto(15);
        dto.Notas = "trae estudios";
        var editado = await Servicio().ReprogramarAsync(turno.Id, dto);

        Assert.Equal(CteEstadosTurno.Confirmado, editado.Estado);
        Assert.Equal("trae estudios", editado.Notas);
    }

    [Fact]
    public async Task Reprogramar_sobre_si_mismo_no_cuenta_como_superposicion()
    {
        var turno = await Servicio().CrearAsync(Dto(15, duracion: 60));

        var movido = await Servicio().ReprogramarAsync(turno.Id, Dto(15, 30, duracion: 60));

        Assert.Equal(new DateTimeOffset(2026, 12, 2, 18, 30, 0, TimeSpan.Zero), movido.Inicio);
    }

    [Fact]
    public async Task Un_turno_cancelado_no_se_puede_modificar()
    {
        var turno = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = "cancelado" });

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().ReprogramarAsync(turno.Id, Dto(17)));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Cancelar_registra_quien_y_por_que()
    {
        var turno = await Servicio().CrearAsync(Dto(15));

        var cancelado = await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = " Cancelado ", Motivo = " viaje " });

        Assert.Equal(CteEstadosTurno.Cancelado, cancelado.Estado);
        Assert.Equal(CteEstadosTurno.CanceladoPorProfesional, cancelado.CanceladoPor);
        Assert.Equal("viaje", cancelado.MotivoCancelacion);
    }

    [Fact]
    public async Task Un_cancelado_no_se_descancela()
    {
        var turno = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = "cancelado" });

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = "confirmado" }));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Atendido_solo_cuando_el_turno_ya_empezo()
    {
        var turno = await Servicio().CrearAsync(Dto(15));

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = "atendido" }));
        Assert.Equal(409, ex.StatusCode);

        _reloj.Ahora = new DateTimeOffset(2026, 12, 2, 15, 10, 0, Ar);
        var atendido = await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = "atendido" });
        Assert.Equal(CteEstadosTurno.Atendido, atendido.Estado);
    }

    [Fact]
    public async Task Estado_desconocido_da_400()
    {
        var turno = await Servicio().CrearAsync(Dto(15));

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = "borrado" }));

        Assert.Equal(400, ex.StatusCode);
    }

    [Theory]
    [InlineData(0)]    // hasta == desde
    [InlineData(-1)]   // invertido
    [InlineData(63)]   // demasiado largo
    public async Task Rango_invalido_da_400(int dias)
    {
        var desde = new DateTimeOffset(2026, 12, 1, 0, 0, 0, Ar);

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().ListarAsync(desde, desde.AddDays(dias)));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Listar_devuelve_los_turnos_que_se_cruzan_con_el_rango_incluidos_cancelados()
    {
        var a = await Servicio().CrearAsync(Dto(15, dia: 2));
        await Servicio().CrearAsync(Dto(15, dia: 9));
        await Servicio().CambiarEstadoAsync(a.Id, new TurnoEstadoDto { Estado = "cancelado" });

        var semana = await Servicio().ListarAsync(
            new DateTimeOffset(2026, 11, 30, 0, 0, 0, Ar), new DateTimeOffset(2026, 12, 7, 0, 0, 0, Ar));

        var unico = Assert.Single(semana);
        Assert.Equal(CteEstadosTurno.Cancelado, unico.Estado);
    }

    // --- Avisos por WhatsApp que dispara la agenda ---

    [Fact]
    public async Task Crear_encola_el_aviso_al_paciente()
    {
        await Servicio().CrearAsync(Dto(15));

        var (turno, tipo) = Assert.Single(_avisos.Encolados);
        Assert.Equal(CteMensajesWhatsapp.TipoAviso, tipo);
        Assert.Equal(_ana.Id, turno.PacienteId);
    }

    [Fact]
    public async Task Mover_la_hora_avisa_el_cambio_y_rearma_el_recordatorio()
    {
        var creado = await Servicio().CrearAsync(Dto(15));
        _turnos.Turnos.Single().RecordatorioEncoladoEn = Ahora.UtcDateTime;

        await Servicio().ReprogramarAsync(creado.Id, Dto(17));

        Assert.Equal(CteMensajesWhatsapp.TipoReprogramado, _avisos.Encolados.Last().Tipo);
        Assert.Null(_turnos.Turnos.Single().RecordatorioEncoladoEn);
    }

    [Fact]
    public async Task Estirar_un_turno_confirmado_no_lo_desconfirma_ni_avisa()
    {
        var creado = await Servicio().CrearAsync(Dto(15, duracion: 45));
        await Servicio().CambiarEstadoAsync(creado.Id, new TurnoEstadoDto { Estado = "confirmado" });

        var estirado = await Servicio().ReprogramarAsync(creado.Id, Dto(15, duracion: 60));

        Assert.Equal(CteEstadosTurno.Confirmado, estirado.Estado);
        Assert.Single(_avisos.Encolados); // solo el del alta
    }

    [Fact]
    public async Task Cancelar_avisa_al_paciente_y_confirmar_no()
    {
        var creado = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(creado.Id, new TurnoEstadoDto { Estado = "confirmado" });
        await Servicio().CambiarEstadoAsync(creado.Id, new TurnoEstadoDto { Estado = "cancelado" });

        Assert.Equal([CteMensajesWhatsapp.TipoAviso, CteMensajesWhatsapp.TipoCancelado],
            _avisos.Encolados.Select(a => a.Tipo).ToArray());
    }

    [Fact]
    public async Task Cambiar_de_paciente_pide_confirmar_de_nuevo_al_nuevo()
    {
        var beto = _pacientes.Agregar("Beto", "Sosa", "5491155556666");
        var creado = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(creado.Id, new TurnoEstadoDto { Estado = "confirmado" });
        _turnos.Turnos.Single().RecordatorioEncoladoEn = Ahora.UtcDateTime;

        var dto = Dto(15);
        dto.PacienteId = beto.Id;
        var cambiado = await Servicio().ReprogramarAsync(creado.Id, dto);

        Assert.Equal(CteEstadosTurno.Pendiente, cambiado.Estado);
        Assert.Null(_turnos.Turnos.Single().RecordatorioEncoladoEn);
        var (turno, tipo) = _avisos.Encolados.Last();
        Assert.Equal(CteMensajesWhatsapp.TipoAviso, tipo);
        Assert.Equal(beto.Id, turno.PacienteId);
    }

    [Fact]
    public async Task La_agenda_trae_la_cantidad_de_notas_vigentes_de_cada_turno()
    {
        var conNotas = await Servicio().CrearAsync(Dto(15));
        var sinNotas = await Servicio().CrearAsync(Dto(17));
        _notas.Agregar(new NotaConsulta { PacienteId = _ana.Id, TurnoId = conNotas.Id, Texto = "nota" });
        _notas.Agregar(new NotaConsulta { PacienteId = _ana.Id, TurnoId = conNotas.Id, Texto = "anulada", Anulada = true });

        var lista = await Servicio().ListarAsync(new DateTimeOffset(2026, 12, 2, 0, 0, 0, Ar), new DateTimeOffset(2026, 12, 3, 0, 0, 0, Ar));

        Assert.Equal(1, lista.Single(t => t.Id == conNotas.Id).CantidadNotas);
        Assert.Equal(0, lista.Single(t => t.Id == sinNotas.Id).CantidadNotas);
        Assert.Equal(1, (await Servicio().ObtenerAsync(conNotas.Id)).CantidadNotas);
    }

    [Fact]
    public async Task La_secretaria_no_ve_ni_la_cantidad_de_notas()
    {
        var conNotas = await Servicio().CrearAsync(Dto(15));
        _notas.Agregar(new NotaConsulta { PacienteId = _ana.Id, TurnoId = conNotas.Id, Texto = "nota" });

        var lista = await Servicio("secretaria").ListarAsync(new DateTimeOffset(2026, 12, 2, 0, 0, 0, Ar), new DateTimeOffset(2026, 12, 3, 0, 0, 0, Ar));

        Assert.Null(lista.Single().CantidadNotas);
        Assert.Null((await Servicio("secretaria").ObtenerAsync(conNotas.Id)).CantidadNotas);
        Assert.Null((await Servicio("secretaria").CrearAsync(Dto(17))).CantidadNotas);
    }

    [Fact]
    public async Task Mover_solo_un_turno_fijo_lo_saca_de_la_serie()
    {
        var creado = await Servicio().CrearAsync(Dto(15));
        var turno = _turnos.Turnos.Single(t => t.Id == creado.Id);
        turno.SerieTurnoId = 9;
        turno.SerieIndice = 3;

        var movido = await Servicio().ReprogramarAsync(creado.Id, Dto(16));

        Assert.Null(movido.SerieTurnoId);
        Assert.Null(turno.SerieIndice);
    }

    [Fact]
    public async Task Editar_las_notas_de_un_turno_fijo_no_lo_saca_de_la_serie()
    {
        var creado = await Servicio().CrearAsync(Dto(15));
        var turno = _turnos.Turnos.Single(t => t.Id == creado.Id);
        turno.SerieTurnoId = 9;
        turno.SerieIndice = 3;

        var dto = Dto(15);
        dto.Notas = "Trae estudios";
        var editado = await Servicio().ReprogramarAsync(creado.Id, dto);

        Assert.Equal(9, editado.SerieTurnoId);
    }


    // ---------- Historial del turno (TUR-4) ----------

    [Fact]
    public async Task Historial_el_alta_queda_a_nombre_de_quien_la_hizo()
    {
        var turno = await Servicio().CrearAsync(Dto(15));

        var fila = Assert.Single(_historial.DelTurno(turno.Id));
        Assert.Equal(CteHistorialTurno.Creado, fila.Accion);
        Assert.Equal(CteHistorialTurno.OrigenUsuario, fila.Origen);
        Assert.Equal(10, fila.UsuarioId);
        Assert.Equal(Ahora.UtcDateTime, fila.Fecha);
        Assert.Equal(10, _turnos.Turnos.Single().CreadoPorUsuarioId);
    }

    [Fact]
    public async Task Historial_mover_un_turno_confirmado_anota_el_horario_y_que_vuelve_a_sin_confirmar()
    {
        var turno = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = CteEstadosTurno.Confirmado });

        await Servicio().ReprogramarAsync(turno.Id, Dto(16, dia: 3));

        var movido = _historial.DelTurno(turno.Id).Last();
        Assert.Equal(CteHistorialTurno.Movido, movido.Accion);
        Assert.Equal("del miércoles 2/12 15:00 a 15:45 al jueves 3/12 16:00 a 16:45 · vuelve a sin confirmar", movido.Detalle);
    }

    [Fact]
    public async Task Historial_estirar_el_turno_anota_el_horario_sin_cambiar_el_estado()
    {
        var turno = await Servicio().CrearAsync(Dto(15));

        await Servicio().ReprogramarAsync(turno.Id, Dto(15, duracion: 60));

        var movido = _historial.DelTurno(turno.Id).Last();
        Assert.Equal(CteHistorialTurno.Movido, movido.Accion);
        Assert.Equal("miércoles 2/12: de 15:00 a 15:45 a 15:00 a 16:00", movido.Detalle);
    }

    [Fact]
    public async Task Historial_confirmar_y_cancelar_anotan_el_cambio_y_el_motivo()
    {
        var turno = await Servicio().CrearAsync(Dto(15));

        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = CteEstadosTurno.Confirmado });
        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = CteEstadosTurno.Cancelado, Motivo = " Viaje " });

        var filas = _historial.DelTurno(turno.Id);
        Assert.Equal([CteHistorialTurno.Creado, CteHistorialTurno.Estado, CteHistorialTurno.Cancelado], filas.Select(f => f.Accion));
        Assert.Equal("sin confirmar → confirmado", filas[1].Detalle);
        Assert.Equal("Viaje", filas[2].Detalle);
        Assert.All(filas, f => Assert.Equal(10, f.UsuarioId));
    }

    [Fact]
    public async Task Historial_cambiar_de_paciente_anota_quien_era_y_quien_es()
    {
        var beto = _pacientes.Agregar("Beto", "Sosa", "5491198765432");
        var turno = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = CteEstadosTurno.Confirmado });

        var dto = Dto(15);
        dto.PacienteId = beto.Id;
        await Servicio().ReprogramarAsync(turno.Id, dto);

        var editado = _historial.DelTurno(turno.Id).Last();
        Assert.Equal(CteHistorialTurno.Editado, editado.Accion);
        Assert.Equal("paciente: Ana Ruiz → Beto Sosa · vuelve a sin confirmar", editado.Detalle);
    }

    [Fact]
    public async Task Historial_un_cambio_que_no_cambia_nada_no_deja_fila()
    {
        var turno = await Servicio().CrearAsync(Dto(15));

        await Servicio().ReprogramarAsync(turno.Id, Dto(15));
        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = CteEstadosTurno.Pendiente });

        Assert.Single(_historial.DelTurno(turno.Id));
    }

    [Fact]
    public async Task Historial_se_lista_del_mas_nuevo_al_mas_viejo()
    {
        var turno = await Servicio().CrearAsync(Dto(15));
        await Servicio().CambiarEstadoAsync(turno.Id, new TurnoEstadoDto { Estado = CteEstadosTurno.Confirmado });

        var lista = await Servicio().HistorialAsync(turno.Id);

        Assert.Equal([CteHistorialTurno.Estado, CteHistorialTurno.Creado], lista.Select(h => h.Accion));
    }

    [Fact]
    public async Task Historial_de_un_turno_que_no_existe_da_404()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().HistorialAsync(99));
        Assert.Equal(404, ex.StatusCode);
    }
}
