using Domain.Entities.Abstractions;

namespace Domain.Entities;

/// <summary>
/// Una persona (<see cref="Acceso"/>) dentro de una cuenta: su rol, su celular para avisos y si está
/// activa ahí (ver CteRoles). Entidad de dominio: se filtra por tenant. Email, clave y nombre son del
/// Acceso y valen para todas sus cuentas (TUR-2). Una persona tiene a lo sumo un Usuario por cuenta.
/// </summary>
public class Usuario : ITenantEntity
{
    public int Id { get; set; }
    public int TenantId { get; set; }
    public int SucursalId { get; set; }
    public int AccesoId { get; set; }

    /// <summary>admin | secretaria</summary>
    public string Rol { get; set; } = null!;

    public bool Activo { get; set; } = true;

    /// <summary>Cuándo aceptó trabajar en esta cuenta. Null = invitación pendiente (TUR-3): no puede
    /// elegir la cuenta ni recibe avisos hasta aceptarla.</summary>
    public DateTime? AceptadoEn { get; set; }

    /// <summary>Celular personal, normalizado para WhatsApp (549 + área + número).
    /// Ahí se le avisa al profesional cuando un paciente cancela.</summary>
    public string? Celular { get; set; }

    /// <summary>Le llega por WhatsApp el aviso de que un paciente canceló (TUR-5). Sin celular no le llega nada.</summary>
    public bool RecibeAvisosWhatsapp { get; set; } = true;

    public Sucursal Sucursal { get; set; } = null!;
    public Acceso Acceso { get; set; } = null!;
}
