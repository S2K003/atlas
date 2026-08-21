using Microsoft.EntityFrameworkCore;

namespace Atlas.Modules.Scenarios.Infrastructure;

/// <summary>EF Core context for the Scenarios module's own schema (docs/ARCHITECTURE.md §7: one schema per module).</summary>
public class ScenariosDbContext(DbContextOptions<ScenariosDbContext> options) : DbContext(options)
{
    public const string Schema = "scenarios";

    public DbSet<ScenarioRecord> Scenarios => Set<ScenarioRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<ScenarioRecord>(entity =>
        {
            entity.ToTable("scenarios");
            entity.HasKey(record => record.Id);
            entity.Property(record => record.Name).IsRequired().HasMaxLength(200);
            entity.Property(record => record.DefinitionJson).HasColumnType("jsonb").IsRequired();
            entity.HasIndex(record => record.Name).IsUnique();
        });

        base.OnModelCreating(modelBuilder);
    }
}
