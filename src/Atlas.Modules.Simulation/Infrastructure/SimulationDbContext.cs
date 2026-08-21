using Microsoft.EntityFrameworkCore;

namespace Atlas.Modules.Simulation.Infrastructure;

/// <summary>
/// EF Core context for the Simulation module's own schema
/// (docs/ARCHITECTURE.md §7: one schema per module, one DbContext per
/// module, no cross-schema joins from application code).
///
/// Had no <see cref="DbSet{TEntity}"/> at all through Stage 6 — entity
/// state lived only in memory (<see cref="SimulationWorld"/>). Stage 7's
/// durable event log (<see cref="EventLogEntry"/>) is the first real
/// table this context owns.
/// </summary>
public class SimulationDbContext(DbContextOptions<SimulationDbContext> options) : DbContext(options)
{
    public const string Schema = "simulation";

    public DbSet<EventLogEntry> EventLog => Set<EventLogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<EventLogEntry>(entity =>
        {
            entity.ToTable("event_log");
            entity.HasKey(row => row.Id);
            entity.Property(row => row.Id).ValueGeneratedOnAdd();
            entity.Property(row => row.EventType).IsRequired().HasMaxLength(200);
            entity.Property(row => row.Source).IsRequired().HasMaxLength(200);
            entity.Property(row => row.ScenarioName).IsRequired().HasMaxLength(200);
            entity.Property(row => row.PayloadJson).HasColumnType("jsonb").IsRequired();

            // The two access patterns replay actually needs: "every event
            // for this run, in order" (the clustered PK already gives
            // insertion order; this index makes the RunId filter itself
            // fast) and "list of runs" (a GroupBy over RunId — no separate
            // index needed for that, it's a full-ish scan either way at
            // this project's scale, see docs/CHANGELOG.md's Stage 7 entry).
            entity.HasIndex(row => new { row.RunId, row.Id });
        });

        base.OnModelCreating(modelBuilder);
    }
}
