using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.Constantes;

namespace Infrastructure.Data;

/// <summary>Historial de cambios de los turnos. Solo se agregan filas; las FK son RESTRICT.</summary>
public partial class TurneroContext
{
    public DbSet<HistorialTurno> HistorialesTurno { get; set; } = null!;

    private static void ConfigurarHistorialTurno(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<HistorialTurno>(entity =>
        {
            entity.ToTable("HistorialesTurno");
            entity.Property(e => e.Origen).IsRequired().HasMaxLength(20);
            entity.Property(e => e.Accion).IsRequired().HasMaxLength(20);
            entity.Property(e => e.Detalle).HasMaxLength(CteHistorialTurno.MaxDetalle);

            entity.HasOne<Tenant>().WithMany().HasForeignKey(e => e.TenantId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_HistorialesTurno_Tenants");
            entity.HasOne(e => e.Turno).WithMany().HasForeignKey(e => e.TurnoId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_HistorialesTurno_Turnos");
            entity.HasOne(e => e.Usuario).WithMany().HasForeignKey(e => e.UsuarioId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_HistorialesTurno_Usuarios");

            // La ficha del turno lista su historial del más nuevo al más viejo.
            entity.HasIndex(e => new { e.TenantId, e.TurnoId, e.Fecha })
                .HasDatabaseName("IX_HistorialesTurno_TenantId_TurnoId_Fecha");
        });

        modelBuilder.Entity<Turno>(entity =>
        {
            entity.HasOne<Usuario>().WithMany().HasForeignKey(e => e.CreadoPorUsuarioId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_Turnos_Usuarios_CreadoPor");
        });
    }
}
