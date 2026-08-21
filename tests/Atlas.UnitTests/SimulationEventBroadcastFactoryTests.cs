using Atlas.Api.Hubs;
using Atlas.Modules.Simulation.Events;
using Atlas.SharedKernel;

namespace Atlas.UnitTests;

public class SimulationEventBroadcastFactoryTests
{
    private static readonly DateTimeOffset Timestamp = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid PlantId = Guid.NewGuid();

    private static EventEnvelope Envelope(string eventType) =>
        new(Guid.NewGuid(), Guid.NewGuid(), null, Timestamp, eventType, 1, "PowerPlant");

    [Fact]
    public void Create_for_PowerGeneratedEvent_carries_the_megawatt_figure_in_the_message()
    {
        var domainEvent = new PowerGeneratedEvent(Envelope("energy.power-plant.generated"), PlantId, 500);

        var broadcast = SimulationEventBroadcastFactory.Create(domainEvent);

        Assert.Equal(PlantId, broadcast.EntityId);
        Assert.Equal(Timestamp, broadcast.Timestamp);
        Assert.Contains("500", broadcast.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Create_for_PowerFailureEvent_produces_a_failure_message()
    {
        var domainEvent = new PowerFailureEvent(Envelope("energy.power-plant.failure"), PlantId);

        var broadcast = SimulationEventBroadcastFactory.Create(domainEvent);

        Assert.Equal(PlantId, broadcast.EntityId);
        Assert.Contains("failure", broadcast.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Create_for_PowerRestoredEvent_produces_a_restored_message()
    {
        var domainEvent = new PowerRestoredEvent(Envelope("energy.power-plant.restored"), PlantId);

        var broadcast = SimulationEventBroadcastFactory.Create(domainEvent);

        Assert.Equal(PlantId, broadcast.EntityId);
        Assert.Contains("restored", broadcast.Message, StringComparison.OrdinalIgnoreCase);
    }
}
