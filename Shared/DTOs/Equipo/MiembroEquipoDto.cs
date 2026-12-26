using System.ComponentModel.DataAnnotations;

namespace Shared.DTOs.Equipo;

/// <summary>Una persona del equipo de la cuenta (TUR-3).</summary>
public class MiembroEquipoDto
{
    /// <summary>Id del Usuario en esta cuenta.</summary>
    public int Id { get; set; }
    public string Nombre { get; set; } = null!;
    public string Email { get; set; } = null!;

    /// <summary>admin | secretaria</summary>
    public string Rol { get; set; } = null!;
    public string? Celular { get; set; }

    /// <summary>Le llega el aviso de cancelación por WhatsApp (TUR-5). Sin celular no le llega igual.</summary>
    public bool RecibeAvisos { get; set; }

    /// <summary>activa | desactivada | invitacion (ver CteEquipo).</summary>
    public string Estado { get; set; } = null!;

    /// <summary>Es quien está mirando la lista.</summary>
    public bool EsYo { get; set; }

    /// <summary>La profesional le puede generar una clave nueva: es secretaria y no trabaja en ninguna
    /// otra cuenta. Si trabaja en otra, la clave se la resetea el soporte.</summary>
    public bool PuedeResetearClave { get; set; }

    /// <summary>Trabaja (o está invitada) en alguna otra cuenta de Turnix.</summary>
    public bool TieneOtrasCuentas { get; set; }
}

/// <summary>Sumar una secretaria. Si el email ya existe en Turnix queda una invitación y el nombre no se usa.</summary>
public class SumarMiembroDto
{
    [Required, MaxLength(150)]
    public string Nombre { get; set; } = null!;

    [Required, EmailAddress, MaxLength(255)]
    public string Email { get; set; } = null!;

    /// <summary>Celular personal (opcional). Se normaliza para WhatsApp.</summary>
    [MaxLength(30)]
    public string? Celular { get; set; }
}

/// <summary>Lo que la profesional puede cambiar de alguien del equipo. Nombre y email son de la persona.</summary>
public class EditarMiembroDto
{
    [MaxLength(30)]
    public string? Celular { get; set; }

    /// <summary>Null = no cambia.</summary>
    public bool? RecibeAvisos { get; set; }
}

/// <summary>Resultado de sumar a alguien: la clave temporal se muestra una sola vez.</summary>
public class SumarMiembroResultadoDto
{
    public MiembroEquipoDto Miembro { get; set; } = null!;

    /// <summary>Solo si la persona era nueva en Turnix. No se vuelve a poder ver.</summary>
    public string? ClaveTemporal { get; set; }

    /// <summary>La persona ya tenía usuario: quedó invitada hasta que acepte.</summary>
    public bool Invitacion { get; set; }
}

public class ClaveTemporalDto
{
    public string ClaveTemporal { get; set; } = null!;
}
