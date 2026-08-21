using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Atlas.Modules.Scenarios.Infrastructure;

public sealed class ScenarioRepository(ScenariosDbContext dbContext) : IScenarioRepository
{
    public async Task<IReadOnlyList<Scenario>> ListAllAsync(CancellationToken cancellationToken = default)
    {
        var customJson = await dbContext.Scenarios
            .AsNoTracking()
            .Select(record => record.DefinitionJson)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return [.. BuiltInScenarios.All, .. customJson.Select(Deserialize)];
    }

    public async Task<Scenario?> FindByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var builtIn = BuiltInScenarios.All.FirstOrDefault(scenario => scenario.Id == id);
        if (builtIn is not null)
        {
            return builtIn;
        }

        var record = await dbContext.Scenarios
            .AsNoTracking()
            .FirstOrDefaultAsync(record => record.Id == id, cancellationToken)
            .ConfigureAwait(false);

        return record is null ? null : Deserialize(record.DefinitionJson);
    }

    public async Task<Scenario> SaveAsync(Scenario scenario, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scenario);

        if (BuiltInScenarios.All.Any(builtIn => builtIn.Id == scenario.Id))
        {
            throw new InvalidOperationException($"'{scenario.Id}' is a built-in scenario Id and cannot be used for a custom scenario.");
        }

        var record = new ScenarioRecord
        {
            Id = scenario.Id,
            Name = scenario.Name,
            DefinitionJson = JsonSerializer.Serialize(scenario),
            CreatedAt = DateTimeOffset.UtcNow, // audit metadata, not simulated time — ADR-003 doesn't apply here
        };

        dbContext.Scenarios.Add(record);
        await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return scenario;
    }

    private static Scenario Deserialize(string json) =>
        JsonSerializer.Deserialize<Scenario>(json)
        ?? throw new InvalidOperationException("Stored scenario definition failed to deserialize.");
}
