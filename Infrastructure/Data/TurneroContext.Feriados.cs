using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shared.Constantes;

namespace Infrastructure.Data;

/// <summary>Feriados nacionales (plataforma, sin tenant) y días propios sin atención de cada cuenta.</summary>
public partial class TurneroContext
{
    public DbSet<Feriado> Feriados { get; set; } = null!;
    public DbSet<DiaNoLaborable> DiasNoLaborables { get; set; } = null!;

    private static void ConfigurarFeriados(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Feriado>(entity =>
        {
            entity.Property(e => e.Nombre).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Tipo).IsRequired().HasMaxLength(20);
            // Puede haber dos feriados el mismo día (ej. un puente que coincide con otro): la clave es fecha + nombre.
            entity.HasIndex(e => new { e.Fecha, e.Nombre }).IsUnique().HasDatabaseName("UX_Feriados_Fecha_Nombre");
        });

        modelBuilder.Entity<DiaNoLaborable>(entity =>
        {
            entity.ToTable("DiasNoLaborables");
            entity.Property(e => e.Motivo).IsRequired().HasMaxLength(CteFeriados.MaxMotivo);
            entity.HasOne<Tenant>().WithMany().HasForeignKey(e => e.TenantId)
                .OnDelete(DeleteBehavior.Cascade).HasConstraintName("FK_DiasNoLaborables_Tenants");
            entity.HasIndex(e => new { e.TenantId, e.Fecha }).IsUnique().HasDatabaseName(CteIndices.DiaNoLaborableFecha);
        });
    }
}
