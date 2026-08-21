namespace Atlas.SharedKernel.RealTime;

/// <summary>
/// A view-model projection of <see cref="ISimulatedEntity"/> for
/// <see cref="WorldHubContract.WorldSnapshotMethod"/> — hubs push
/// projections built from domain state, never the simulation's internal
/// types directly (ADR-004).
/// </summary>
public sealed record EntitySnapshotDto(Guid Id, string Type, string Name, string Status, double Health, DateTimeOffset UpdatedAt)
{
    public static EntitySnapshotDto FromEntity(ISimulatedEntity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return new EntitySnapshotDto(entity.Id, entity.Type, entity.Name, entity.Status.ToString(), entity.Health, entity.UpdatedAt);
    }
}
