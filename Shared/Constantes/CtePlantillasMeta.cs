namespace Shared.Constantes;

/// <summary>
/// Plantillas aprobadas por Meta para el canal oficial (WhatsApp Cloud API). Todo mensaje que inicia
/// conversación tiene que salir con una de estas: texto fijo, variables posicionales y, cuando pide
/// respuesta, botones de respuesta rápida cuyo payload (SI / NO) entra al mismo flujo que el "Sí"/"No"
/// escrito. Las respuestas automáticas (gracias por confirmar, cancelación recibida) salen como texto
/// libre: van dentro de las 24 h que abre el mensaje del paciente.
/// Se crean en la cuenta de WhatsApp de cada profesional al conectarla. Cambiar un texto = nombre nuevo
/// (Meta no deja editar una plantilla aprobada sin volver a revisarla).
/// </summary>
public static class CtePlantillasMeta
{
    public const string Idioma = "es_AR";
    public const string Categoria = "UTILITY";

    public const string PayloadSi = "SI";
    public const string PayloadNo = "NO";

    /// <summary>Qué dato va en cada variable {{n}}, en orden.</summary>
    public enum Variable { Paciente, PacienteCompleto, Profesional, Fecha, Hora, Lugar }

    public sealed record Boton(string Texto, string Payload);

    public sealed record Definicion(string Nombre, string Cuerpo, IReadOnlyList<Variable> Variables, IReadOnlyList<Boton> Botones)
    {
        /// <summary>Valores de ejemplo que Meta pide al crear la plantilla, uno por variable.</summary>
        public IReadOnlyList<string> Ejemplo => Variables.Select(v => v switch
        {
            Variable.Paciente => "Ana",
            Variable.PacienteCompleto => "Ana Ruiz",
            Variable.Profesional => "Lic. Laura Gómez",
            Variable.Fecha => "jueves 3/12",
            Variable.Hora => "15:00",
            _ => "Consultorio Palermo (Gorriti 1234)",
        }).ToList();
    }

    private static readonly Variable[] DatosTurno =
        [Variable.Paciente, Variable.Profesional, Variable.Fecha, Variable.Hora, Variable.Lugar];

    private static readonly Boton[] SiNo = [new("Sí, voy", PayloadSi), new("No puedo", PayloadNo)];

    public static readonly Definicion AvisoTurno = new("turnix_aviso_turno",
        "¡Hola {{1}}! Te agendamos un turno con {{2}} el {{3}} a las {{4}} en {{5}}. ¿Podés venir?",
        DatosTurno, SiNo);

    public static readonly Definicion TurnoReprogramado = new("turnix_turno_reprogramado",
        "¡Hola {{1}}! Tu turno con {{2}} cambió de horario: ahora es el {{3}} a las {{4}} en {{5}}. ¿Podés venir?",
        DatosTurno, SiNo);

    public static readonly Definicion Recordatorio = new("turnix_recordatorio",
        "¡Hola {{1}}! Te recordamos tu turno con {{2}} el {{3}} a las {{4}} en {{5}}. ¿Venís?",
        DatosTurno, SiNo);

    public static readonly Definicion RecordatorioConfirmado = new("turnix_recordatorio_confirmado",
        "¡Hola {{1}}! Te recordamos tu turno con {{2}} el {{3}} a las {{4}} en {{5}}. ¡Te esperamos! Si al final no podés venir, tocá el botón y liberamos el horario.",
        DatosTurno, [new("No puedo ir", PayloadNo)]);

    public static readonly Definicion TurnoCancelado = new("turnix_turno_cancelado",
        "Hola {{1}}, te avisamos que se canceló tu turno con {{2}} del {{3}} a las {{4}}. Para coordinar otro, comunicate con el consultorio.",
        [Variable.Paciente, Variable.Profesional, Variable.Fecha, Variable.Hora], []);

    public static readonly Definicion TurnoFijoTerminado = new("turnix_turno_fijo_terminado",
        "Hola {{1}}, te avisamos que tu turno fijo con {{2}} se dio de baja a partir del {{3}}. Para coordinar otro, comunicate con el consultorio.",
        [Variable.Paciente, Variable.Profesional, Variable.Fecha], []);

    // v2 (TUR-5): nombra a la profesional, porque el aviso también le llega a la secretaria, que puede trabajar
    // con varias. Las plantillas de Meta no se editan: es una nueva. Las cuentas conectadas antes la crean con
    // POST /api/whatsapp/oficial/plantillas.
    public static readonly Definicion AvisoProfesional = new("turnix_aviso_profesional_v2",
        "Aviso de Turnix para {{1}}: {{2}} canceló por WhatsApp su turno del {{3}} a las {{4}}. El horario quedó libre en la agenda.",
        [Variable.Profesional, Variable.PacienteCompleto, Variable.Fecha, Variable.Hora], []);

    public static readonly IReadOnlyList<Definicion> Todas =
        [AvisoTurno, TurnoReprogramado, Recordatorio, RecordatorioConfirmado, TurnoCancelado, TurnoFijoTerminado, AvisoProfesional];

    /// <summary>
    /// Plantilla con la que sale un mensaje de la cola. Null = va como texto libre (respuestas dentro de
    /// la ventana de 24 h). El recordatorio se decide al enviar: si el turno ya está confirmado no vuelve a
    /// pedir confirmación.
    /// </summary>
    public static Definicion? Para(string tipo, bool turnoConfirmado) => tipo switch
    {
        CteMensajesWhatsapp.TipoAviso or CteMensajesWhatsapp.TipoAvisoSerie => AvisoTurno,
        CteMensajesWhatsapp.TipoReprogramado or CteMensajesWhatsapp.TipoSerieReprogramada => TurnoReprogramado,
        CteMensajesWhatsapp.TipoRecordatorio => turnoConfirmado ? RecordatorioConfirmado : Recordatorio,
        CteMensajesWhatsapp.TipoCancelado => TurnoCancelado,
        CteMensajesWhatsapp.TipoSerieTerminada => TurnoFijoTerminado,
        CteMensajesWhatsapp.TipoAvisoProfesional => AvisoProfesional,
        _ => null,
    };
}
