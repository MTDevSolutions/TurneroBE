using Application.Exceptions;
using Application.Services;
using Domain.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using Shared.Constantes;
using Shared.DTOs.Turno;
using Tests.Fakes;

namespace Tests.Services;

/// <summary>
/// Turnos fijos: cada repetición es un turno común, las fechas ocupadas se saltean, al paciente le llega
/// un solo aviso por la serie, y cambiar o terminar "desde este turno" no toca los anteriores.
/// </summary>
public class SerieTurnoServiceTests
{
    // "Ahora" = martes 1/12/2026 12:00 UTC (09:00 en Argentina).
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Ar = TimeSpan.FromHours(-3);
    private const int Cuenta = 1;

    private readonly SerieTurnoRepositoryFake _series = new();
    private readonly FeriadoRepositoryFake _feriados = new();
    private readonly TurnoRepositoryFake _turnos = new();
    private readonly PacienteRepositoryFake _pacientes = new();
    private readonly SucursalRepositoryFake _sucursales = new();
    private readonly ConfiguracionRepositoryFake _config = new(new Configuracion { DuracionTurnoMinutos = 45 });
    private readonly AvisoTurnoServiceFake _avisos = new();
    private readonly MensajeWhatsappRepositoryFake _mensajes = new();
    private readonly UnitOfWorkFake _uow = new();
    private readonly RelojFake _reloj = new(Ahora);
    private readonly Paciente _ana;

    public SerieTurnoServiceTests()
    {
        _ana = _pacientes.Agregar("Ana", "Ruiz", "5491123456789");
        _sucursales.Agregar("Palermo");
    }

    private readonly HistorialTurnoRepositoryFake _historial = new();

    private RegistroHistorialTurno Registro(int usuarioId = 10) => new(_historial, new SecurityContextServiceFake(usuarioId), _reloj);

    private SerieTurnoService Servicio() => new(_series, _turnos, _pacientes, _sucursales, _config, _avisos, _mensajes,
        new GeneradorSerieTurno(_turnos, _feriados), Registro(), new TenantContextFake(Cuenta), _uow, _reloj);

    // Miércoles 2/12/2026 a las 17:00 de Argentina.
    private SerieTurnoCrearDto Dto(int intervalo = 1, DateOnly? hasta = null, int? cantidad = null, int hora = 17,
        bool saltearFeriados = false) => new()
    {
        SaltearFeriados = saltearFeriados,
        PacienteId = _ana.Id,
        Inicio = new DateTimeOffset(2026, 12, 2, hora, 0, 0, Ar),
        IntervaloSemanas = intervalo,
        HastaFecha = hasta,
        CantidadSesiones = cantidad,
    };

    private Turno Ocupar(DateTimeOffset inicio, int minutos = 45)
    {
        var otro = _pacientes.Agregar("Otro", "Paciente", "5491100000000");
        var t = new Turno
        {
            TenantId = Cuenta, PacienteId = otro.Id, Paciente = otro, SucursalId = 1, Inicio = inicio.UtcDateTime,
            Fin = inicio.UtcDateTime.AddMinutes(minutos), Estado = CteEstadosTurno.Pendiente,
        };
        _turnos.Agregar(t);
        return t;
    }

    [Fact]
    public async Task Sin_fin_genera_las_proximas_8_semanas_a_la_misma_hora()
    {
        var r = await Servicio().CrearAsync(Dto());

        // 2/12 + 7k días < 1/12 + 56 días → k = 0..7
        Assert.Equal(8, r.Turnos.Count);
        Assert.All(r.Turnos, t =>
        {
            Assert.Equal(DayOfWeek.Wednesday, t.Inicio.ToOffset(Ar).DayOfWeek);
            Assert.Equal(17, t.Inicio.ToOffset(Ar).Hour);
            Assert.Equal(TimeSpan.FromMinutes(45), t.Fin - t.Inicio);
            Assert.Equal(r.SerieTurnoId, t.SerieTurnoId);
            Assert.Equal(1, t.SerieIntervaloSemanas);
        });
        var serie = Assert.Single(_series.Series);
        Assert.True(serie.Activa);
        Assert.Equal(8, serie.ProximoIndice);
        Assert.Equal(new DateTime(2027, 1, 27, 20, 0, 0, DateTimeKind.Utc), serie.ProximoInicio);
        Assert.Equal(1, _uow.Guardados);
    }

    [Fact]
    public async Task Al_paciente_le_llega_un_solo_aviso_por_la_serie()
    {
        var r = await Servicio().CrearAsync(Dto());

        var (turno, tipo) = Assert.Single(_avisos.Encolados);
        Assert.Equal(CteMensajesWhatsapp.TipoAvisoSerie, tipo);
        Assert.Equal(r.Turnos[0].Inicio.UtcDateTime, turno.Inicio);
    }

    [Fact]
    public async Task Cada_2_semanas_hasta_una_fecha_genera_todas_juntas()
    {
        var r = await Servicio().CrearAsync(Dto(intervalo: 2, hasta: new DateOnly(2027, 3, 31)));

        // 2/12, 16/12, 30/12, 13/1, 27/1, 10/2, 24/2, 10/3, 24/3
        Assert.Equal(9, r.Turnos.Count);
        Assert.Equal(new DateOnly(2027, 3, 24), DateOnly.FromDateTime(r.Turnos[^1].Inicio.ToOffset(Ar).DateTime));
        var serie = Assert.Single(_series.Series);
        Assert.False(serie.Activa); // ya no queda nada por generar
        Assert.Null(serie.ProximoInicio);
    }

    [Fact]
    public async Task Con_cantidad_de_sesiones_genera_esa_cantidad()
    {
        var r = await Servicio().CrearAsync(Dto(cantidad: 10));

        Assert.Equal(10, r.Turnos.Count);
        Assert.False(_series.Series[0].Activa);
    }

    [Fact]
    public async Task Las_fechas_ocupadas_se_saltean_y_se_informan()
    {
        var ocupado = new DateTimeOffset(2026, 12, 16, 17, 30, 0, Ar);
        Ocupar(ocupado);

        var r = await Servicio().CrearAsync(Dto(cantidad: 4));

        Assert.Equal(3, r.Turnos.Count);
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 17, 0, 0, Ar), Assert.Single(r.FechasSuperpuestas));
        Assert.DoesNotContain(r.Turnos, t => t.Inicio == new DateTimeOffset(2026, 12, 16, 17, 0, 0, Ar));
    }

    [Fact]
    public async Task Si_el_primer_turno_esta_ocupado_da_409_y_no_crea_nada()
    {
        Ocupar(new DateTimeOffset(2026, 12, 2, 17, 0, 0, Ar));

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CrearAsync(Dto()));

        Assert.Equal(409, ex.StatusCode);
        Assert.Empty(_series.Series);
        Assert.Equal(0, _uow.Guardados);
    }

    [Theory]
    [InlineData(3, null, null)]          // frecuencia inválida
    [InlineData(1, "2027-01-01", 5)]      // fecha y cantidad a la vez
    [InlineData(1, "2026-12-02", null)]   // fin el mismo día del primero
    [InlineData(1, "2028-01-01", null)]   // más de un año
    [InlineData(1, null, 60)]             // demasiadas sesiones
    public async Task Datos_invalidos_dan_400(int intervalo, string? hasta, int? cantidad)
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CrearAsync(
            Dto(intervalo, hasta is null ? null : DateOnly.Parse(hasta), cantidad)));

        Assert.Equal(400, ex.StatusCode);
        Assert.Empty(_series.Series);
    }

    [Fact]
    public async Task En_el_pasado_da_400()
    {
        var dto = Dto();
        dto.Inicio = new DateTimeOffset(2026, 12, 1, 8, 0, 0, Ar); // 08:00 AR < 09:00 AR
        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().CrearAsync(dto));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Cambiar_desde_un_turno_mueve_ese_y_los_siguientes_y_no_los_anteriores()
    {
        var r = await Servicio().CrearAsync(Dto(cantidad: 5));
        _avisos.Encolados.Clear();
        foreach (var t in _turnos.Turnos) t.Estado = CteEstadosTurno.Confirmado;
        var tercero = r.Turnos[2];

        // Desde el 3ro (16/12): jueves a las 18.
        var e = await Servicio().EditarDesdeAsync(tercero.Id, new SerieTurnoEditarDto
        {
            Inicio = new DateTimeOffset(2026, 12, 17, 18, 0, 0, Ar),
        });

        Assert.Equal(3, e.Turnos.Count);
        Assert.All(e.Turnos, t =>
        {
            Assert.Equal(DayOfWeek.Thursday, t.Inicio.ToOffset(Ar).DayOfWeek);
            Assert.Equal(18, t.Inicio.ToOffset(Ar).Hour);
            Assert.Equal(CteEstadosTurno.Pendiente, t.Estado); // la confirmación era del horario anterior
        });
        var anteriores = _turnos.Turnos.Where(t => t.SerieIndice < 2).ToList();
        Assert.All(anteriores, t => Assert.Equal(DayOfWeek.Wednesday, t.Inicio.AddHours(-3).DayOfWeek));
        Assert.All(anteriores, t => Assert.Equal(CteEstadosTurno.Confirmado, t.Estado));

        var (avisado, tipo) = Assert.Single(_avisos.Encolados);
        Assert.Equal(CteMensajesWhatsapp.TipoSerieReprogramada, tipo);
        Assert.Equal(tercero.Id, avisado.Id);
    }

    [Fact]
    public async Task Cambiar_el_horario_cancela_las_fechas_que_chocan_y_las_informa()
    {
        var r = await Servicio().CrearAsync(Dto(cantidad: 3));
        Ocupar(new DateTimeOffset(2026, 12, 17, 18, 0, 0, Ar)); // choca con la 3ra en el horario nuevo

        var e = await Servicio().EditarDesdeAsync(r.Turnos[0].Id, new SerieTurnoEditarDto
        {
            Inicio = new DateTimeOffset(2026, 12, 3, 18, 0, 0, Ar),
        });

        Assert.Equal(2, e.Turnos.Count);
        Assert.Equal(new DateTimeOffset(2026, 12, 17, 18, 0, 0, Ar), Assert.Single(e.FechasSuperpuestas));
        var cancelado = _turnos.Turnos.Single(t => t.Id == r.Turnos[2].Id);
        Assert.Equal(CteEstadosTurno.Cancelado, cancelado.Estado);
        Assert.Equal(CteSeriesTurno.MotivoSuperposicion, cancelado.MotivoCancelacion);
    }

    [Fact]
    public async Task Cambiar_un_turno_suelto_como_serie_da_409()
    {
        var suelto = Ocupar(new DateTimeOffset(2026, 12, 2, 17, 0, 0, Ar));

        var ex = await Assert.ThrowsAsync<AppException>(() => Servicio().EditarDesdeAsync(suelto.Id,
            new SerieTurnoEditarDto { Inicio = new DateTimeOffset(2026, 12, 3, 18, 0, 0, Ar) }));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Terminar_cancela_desde_ese_turno_con_un_solo_aviso_y_corta_la_serie()
    {
        var r = await Servicio().CrearAsync(Dto());
        _avisos.Encolados.Clear();

        var t = await Servicio().TerminarDesdeAsync(r.Turnos[3].Id, new SerieTurnoTerminarDto { Motivo = "Alta" });

        Assert.Equal(5, t.Turnos.Count); // del 4to al 8vo
        Assert.All(t.Turnos, x => Assert.Equal(CteEstadosTurno.Cancelado, x.Estado));
        Assert.All(t.Turnos, x => Assert.Equal("Alta", x.MotivoCancelacion));
        Assert.Equal(3, _turnos.Turnos.Count(x => x.Estado == CteEstadosTurno.Pendiente));

        var (avisado, tipo) = Assert.Single(_avisos.Encolados);
        Assert.Equal(CteMensajesWhatsapp.TipoSerieTerminada, tipo);
        Assert.Equal(r.Turnos[3].Id, avisado.Id);

        var serie = _series.Series[0];
        Assert.False(serie.Activa);
        Assert.NotNull(serie.FechaBaja);
    }

    [Fact]
    public async Task El_worker_suma_las_semanas_que_entran_en_la_ventana()
    {
        await Servicio().CrearAsync(Dto());
        foreach (var t in _turnos.Turnos) t.TenantId = Cuenta;
        _series.Series[0].TenantId = Cuenta;

        // Una semana después entra una repetición más (la 9na, 27/1).
        var procesador = new ProcesadorSeriesTurno(_series, new GeneradorSerieTurno(_turnos, _feriados), Registro(usuarioId: 0), _uow,
            NullLogger<ProcesadorSeriesTurno>.Instance);
        var generados = await procesador.ProcesarAsync(Ahora.UtcDateTime.AddDays(7), CancellationToken.None);

        Assert.Equal(1, generados);
        Assert.Equal(9, _turnos.Turnos.Count);
        Assert.Equal(new DateTime(2027, 1, 27, 20, 0, 0, DateTimeKind.Utc), _turnos.Turnos[^1].Inicio);
        Assert.Equal(Cuenta, _turnos.Turnos[^1].TenantId);

        // Otra pasada en el mismo momento no duplica nada.
        Assert.Equal(0, await procesador.ProcesarAsync(Ahora.UtcDateTime.AddDays(7), CancellationToken.None));
    }

    [Fact]
    public async Task El_worker_corta_la_serie_de_un_paciente_desactivado()
    {
        await Servicio().CrearAsync(Dto());
        _ana.Activo = false;

        var procesador = new ProcesadorSeriesTurno(_series, new GeneradorSerieTurno(_turnos, _feriados), Registro(usuarioId: 0), _uow,
            NullLogger<ProcesadorSeriesTurno>.Instance);
        await procesador.ProcesarAsync(Ahora.UtcDateTime.AddDays(7), CancellationToken.None);

        Assert.False(_series.Series[0].Activa);
        Assert.Equal(8, _turnos.Turnos.Count);
    }

    [Fact]
    public async Task Las_fechas_en_feriado_se_agendan_igual_y_se_avisan()
    {
        _feriados.Feriados.Add(new Feriado { Fecha = new DateOnly(2026, 12, 9), Nombre = "Feriado de prueba", Tipo = "inamovible" });

        var r = await Servicio().CrearAsync(Dto(cantidad: 3));

        Assert.Equal(3, r.Turnos.Count);
        Assert.Equal(new DateTimeOffset(2026, 12, 9, 17, 0, 0, Ar), Assert.Single(r.FechasEnFeriado));
    }

    [Fact]
    public async Task Con_saltear_feriados_no_se_agendan_los_feriados_ni_los_dias_propios()
    {
        _feriados.Feriados.Add(new Feriado { Fecha = new DateOnly(2026, 12, 9), Nombre = "Feriado de prueba", Tipo = "inamovible" });
        _feriados.Propios.Add(new DiaNoLaborable { Id = 1, Fecha = new DateOnly(2026, 12, 23), Motivo = "Vacaciones" });

        var r = await Servicio().CrearAsync(Dto(cantidad: 4, saltearFeriados: true));

        Assert.Equal(2, r.Turnos.Count); // 2/12 y 16/12
        Assert.Equal(2, r.FechasEnFeriado.Count);
        Assert.True(_series.Series[0].SaltearFeriados);
    }

    [Fact]
    public async Task El_worker_respeta_saltear_feriados()
    {
        await Servicio().CrearAsync(Dto(saltearFeriados: true));
        _feriados.Feriados.Add(new Feriado { Fecha = new DateOnly(2027, 1, 27), Nombre = "Feriado de prueba", Tipo = "puente" });

        var procesador = new ProcesadorSeriesTurno(_series, new GeneradorSerieTurno(_turnos, _feriados), Registro(usuarioId: 0), _uow,
            NullLogger<ProcesadorSeriesTurno>.Instance);
        await procesador.ProcesarAsync(Ahora.UtcDateTime.AddDays(7), CancellationToken.None);

        Assert.Equal(8, _turnos.Turnos.Count); // la del 27/1 se salteó
        Assert.Equal(9, _series.Series[0].ProximoIndice);
    }


    // ---------- Historial del turno (TUR-4) ----------

    [Fact]
    public async Task Historial_cada_fecha_del_turno_fijo_queda_creada_por_la_profesional()
    {
        await Servicio().CrearAsync(Dto(cantidad: 3));

        Assert.Equal(3, _historial.Filas.Count);
        Assert.All(_historial.Filas, f =>
        {
            Assert.Equal(CteHistorialTurno.Creado, f.Accion);
            Assert.Equal(CteHistorialTurno.OrigenUsuario, f.Origen);
            Assert.Equal(10, f.UsuarioId);
            Assert.Equal("turno fijo semanal", f.Detalle);
        });
        Assert.All(_turnos.Turnos, t => Assert.Equal(10, t.CreadoPorUsuarioId));
    }

    [Fact]
    public async Task Historial_el_worker_anota_las_fechas_que_suma_como_sistema()
    {
        await Servicio().CrearAsync(Dto());
        foreach (var t in _turnos.Turnos) t.TenantId = Cuenta;
        _series.Series[0].TenantId = Cuenta;
        var antes = _historial.Filas.Count;

        var procesador = new ProcesadorSeriesTurno(_series, new GeneradorSerieTurno(_turnos, _feriados), Registro(usuarioId: 0), _uow,
            NullLogger<ProcesadorSeriesTurno>.Instance);
        await procesador.ProcesarAsync(Ahora.UtcDateTime.AddDays(7), CancellationToken.None);

        var nueva = Assert.Single(_historial.Filas.Skip(antes));
        Assert.Equal(CteHistorialTurno.OrigenSistema, nueva.Origen);
        Assert.Null(nueva.UsuarioId);
        Assert.Equal(Cuenta, nueva.TenantId); // el worker no tiene cuenta en contexto: va explícita
        Assert.Null(_turnos.Turnos[^1].CreadoPorUsuarioId);
    }

    [Fact]
    public async Task Historial_terminar_anota_la_cancelacion_de_cada_fecha()
    {
        var r = await Servicio().CrearAsync(Dto());
        var antes = _historial.Filas.Count;

        await Servicio().TerminarDesdeAsync(r.Turnos[3].Id, new SerieTurnoTerminarDto { Motivo = "Alta" });

        var filas = _historial.Filas.Skip(antes).ToList();
        Assert.Equal(5, filas.Count);
        Assert.All(filas, f =>
        {
            Assert.Equal(CteHistorialTurno.Cancelado, f.Accion);
            Assert.Equal("Alta · se terminó el turno fijo", f.Detalle);
        });
    }

    [Fact]
    public async Task Historial_cambiar_el_horario_anota_cada_fecha_movida()
    {
        var r = await Servicio().CrearAsync(Dto(cantidad: 3));
        var antes = _historial.Filas.Count;

        await Servicio().EditarDesdeAsync(r.Turnos[1].Id, new SerieTurnoEditarDto { Inicio = new DateTimeOffset(2026, 12, 9, 18, 0, 0, Ar) });

        var filas = _historial.Filas.Skip(antes).ToList();
        Assert.Equal(2, filas.Count); // la 2da y la 3ra
        Assert.All(filas, f => Assert.Equal(CteHistorialTurno.Movido, f.Accion));
        Assert.Equal("miércoles 9/12: de 17:00 a 17:45 a 18:00 a 18:45 · turno fijo, este y los siguientes", filas[0].Detalle);
    }
}
