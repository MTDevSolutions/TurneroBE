using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

/// <summary>
/// Turnos fijos. La serie no se borra nunca: cuando se termina queda inactiva y sus turnos pasados
/// siguen apuntándole (por eso la FK de Turnos es RESTRICT).
/// </summary>
public partial class TurneroContext
{
    public DbSet<SerieTurno> SeriesTurno { get; set; } = null!;

    private static void ConfigurarSeriesTurno(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SerieTurno>(entity =>
        {
            entity.ToTable("SeriesTurno", t =>
            {
                t.HasCheckConstraint("CK_SeriesTurno_IntervaloSemanas", "\"IntervaloSemanas\" IN (1, 2)");
                t.HasCheckConstraint("CK_SeriesTurno_DuracionMinutos", "\"DuracionMinutos\" > 0");
            });
            entity.Property(e => e.Notas).HasMaxLength(500);
            entity.Property(e => e.Activa).HasDefaultValue(true);
            entity.Property(e => e.FechaAlta).HasDefaultValueSql("now()");

            entity.HasOne<Tenant>().WithMany().HasForeignKey(e => e.TenantId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_SeriesTurno_Tenants");
            entity.HasOne(e => e.Paciente).WithMany().HasForeignKey(e => e.PacienteId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_SeriesTurno_Pacientes");
            entity.HasOne(e => e.Sucursal).WithMany().HasForeignKey(e => e.SucursalId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_SeriesTurno_Sucursales");

            // El worker busca las series activas cuya próxima repetición entra en la ventana.
            entity.HasIndex(e => e.ProximoInicio).HasFilter("\"Activa\"").HasDatabaseName("IX_SeriesTurno_ProximoInicio_Activas");
            entity.HasIndex(e => e.TenantId).HasDatabaseName("IX_SeriesTurno_TenantId");

            entity.Property<uint>("xmin").IsRowVersion();
        });

        modelBuilder.Entity<Turno>(entity =>
        {
            entity.HasOne(e => e.SerieTurno).WithMany().HasForeignKey(e => e.SerieTurnoId)
                .OnDelete(DeleteBehavior.Restrict).HasConstraintName("FK_Turnos_SeriesTurno");

            // Una repetición de una serie existe una sola vez (no se duplica si el worker corre dos veces).
            entity.HasIndex(e => new { e.SerieTurnoId, e.SerieIndice }).IsUnique()
                .HasFilter("\"SerieTurnoId\" IS NOT NULL")
                .HasDatabaseName("UX_Turnos_SerieTurnoId_SerieIndice");
        });
    }
}
