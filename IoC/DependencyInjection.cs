using Application.Helpers;
using Application.Interfaces;
using Application.Interfaces.Auth;
using Application.Services;
using Application.UseCases.Auth;
using Application.UseCases.Security_Context;
using Infrastructure.Data;
using Infrastructure.Security;
using Infrastructure.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shared.Settings;

namespace IoC;

/// <summary>
/// Registro centralizado de servicios. Web referencia solo a IoC.
/// Acá se irán sumando repositorios y servicios a medida que crezcan las features.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddProjectServices(this IServiceCollection services)
    {
        // Unit of Work: punto de commit centralizado
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        // Contexto de seguridad (usuario autenticado)
        services.AddScoped<ISecurityContextService, CurrentUserService>();

        // Contexto de tenant (multi-tenant, resuelto desde el JWT)
        services.AddScoped<ITenantContext, TenantContext>();

        // Generación de JWT
        services.AddScoped<JwtTokenGenerator>();

        // Auth: hashing de passwords
        services.AddSingleton<IPasswordService, BcryptPasswordService>();

        // Auth: login de superadmin
        services.AddScoped<ISuperadminRepository, SuperadminRepository>();
        services.AddScoped<AutenticacionSuperadmin>();

        // Auth: login de usuario de la cuenta
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddScoped<AutenticacionUsuario>();
        services.AddScoped<IAccesoRepository, AccesoRepository>();

        // Dominio: consultorios (sucursales)
        services.AddScoped<ISucursalRepository, SucursalRepository>();
        services.AddScoped<ISucursalService, SucursalService>();

        // Dominio: configuración de la agenda por cuenta
        services.AddScoped<IConfiguracionRepository, ConfiguracionRepository>();
        services.AddScoped<IConfiguracionService, ConfiguracionService>();

        // Dominio: pacientes y agenda
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IPacienteRepository, PacienteRepository>();
        services.AddScoped<IPacienteService, PacienteService>();
        services.AddScoped<ITurnoRepository, TurnoRepository>();
        services.AddScoped<ITurnoService, TurnoService>();
        services.AddScoped<IHistorialTurnoRepository, HistorialTurnoRepository>();
        services.AddScoped<RegistroHistorialTurno>();
        services.AddScoped<ISerieTurnoRepository, SerieTurnoRepository>();
        services.AddScoped<ISerieTurnoService, SerieTurnoService>();
        services.AddScoped<GeneradorSerieTurno>();

        // Dominio: notas de consulta y ficha del paciente
        services.AddScoped<INotaConsultaRepository, NotaConsultaRepository>();
        services.AddScoped<INotaConsultaService, NotaConsultaService>();
        services.AddScoped<IFichaPacienteService, FichaPacienteService>();

        // Plataforma: gestión de cuentas (superadmin)
        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<ITenantAdminService, TenantAdminService>();
        services.AddScoped<IPlataformaInfoService, PlataformaInfoService>();
        services.AddScoped<ProcesadorSuspensiones>();
        services.AddHostedService<SuspensionPorFaltaDePagoWorker>(); // suspende las cuentas con la gracia vencida

        // Multi-tenant: estado de la cuenta (suspensión y términos de uso)
        services.AddScoped<ITenantEstadoService, TenantEstadoService>();
        services.AddScoped<IUsuarioEstadoService, UsuarioEstadoService>();
        services.AddScoped<IEquipoService, EquipoService>();
        services.AddScoped<IPerfilService, PerfilService>();
        services.AddScoped<ITerminosService, TerminosService>();

        // WhatsApp (Wabix Gateway): config desde la sección "WhatsappGateway"; timeout por config.
        services.AddOptions<WhatsappGatewaySettings>().BindConfiguration(WhatsappGatewaySettings.Seccion);
        services.AddHttpClient<IWhatsappGateway, WhatsappGatewayClient>()
            .ConfigureHttpClient((sp, client) => client.Timeout = TimeSpan.FromSeconds(
                Math.Max(1, sp.GetRequiredService<IOptions<WhatsappGatewaySettings>>().Value.TimeoutSegundos)));
        // WhatsApp por la API oficial de Meta (Wabix Oficial): sección "WhatsappOficial". Sin config, apagado.
        services.AddOptions<WhatsappOficialSettings>().BindConfiguration(WhatsappOficialSettings.Seccion);
        services.AddHttpClient<IWhatsappOficial, WhatsappOficialClient>()
            .ConfigureHttpClient((sp, client) => client.Timeout = TimeSpan.FromSeconds(
                Math.Max(1, sp.GetRequiredService<IOptions<WhatsappOficialSettings>>().Value.TimeoutSegundos)));
        services.AddScoped<IWhatsappOficialService, WhatsappOficialService>();
        services.AddScoped<IMensajeWhatsappRepository, MensajeWhatsappRepository>();
        services.AddScoped<IMensajeEntranteRepository, MensajeEntranteRepository>();
        services.AddScoped<IRespuestaWhatsappRepository, RespuestaWhatsappRepository>();
        services.AddScoped<IPlantillaMensajeRepository, PlantillaMensajeRepository>();
        services.AddScoped<IPlantillaMensajeService, PlantillaMensajeService>();
        services.AddScoped<IAvisoTurnoService, AvisoTurnoService>();
        services.AddScoped<IRespuestaWhatsappService, RespuestaWhatsappService>();
        services.AddScoped<IWhatsappConexionService, WhatsappConexionService>();
        services.AddScoped<IAvisoSesionWhatsappService, AvisoSesionWhatsappService>();
        services.AddScoped<IHistorialWhatsappService, HistorialWhatsappService>();
        services.AddScoped<ProcesadorEnvioWhatsapp>();
        services.AddScoped<ProcesadorRecordatorios>();
        services.AddScoped<ProcesadorSeriesTurno>();

        // Feriados: los nacionales se bajan una vez por día (ArgentinaDatos, Nager.Date de respaldo).
        services.AddScoped<IFeriadoRepository, FeriadoRepository>();
        services.AddScoped<IFeriadoService, FeriadoService>();
        services.AddScoped<SincronizadorFeriados>();
        services.AddHttpClient<IProveedorFeriados, ProveedorFeriados>()
            .ConfigureHttpClient(client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddHostedService<EnvioWhatsappWorker>();   // outbox: manda los pendientes al gateway
        services.AddHostedService<RecordatoriosWorker>();   // encola los recordatorios que tocan
        services.AddHostedService<SeriesTurnoWorker>();
        services.AddHostedService<FeriadosWorker>();        // baja los feriados nacionales del año y el siguiente     // corre la ventana de los turnos fijos sin fin

        return services;
    }
}
