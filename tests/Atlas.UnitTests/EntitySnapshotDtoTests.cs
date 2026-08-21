using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel.RealTime;

namespace Atlas.UnitTests;

public class EntitySnapshotDtoTests
{
    [Fact]
    public void FromEntity_projects_the_common_ISimulatedEntity_shape()
    {
        var now = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var plant = new PowerPlant(Guid.NewGuid(), "Test Plant", location: null, capacityMegaWatts: 250, now);

        var dto = EntitySnapshotDto.FromEntity(plant);

        Assert.Equal(plant.Id, dto.Id);
        Assert.Equal("PowerPlant", dto.Type);
        Assert.Equal("Test Plant", dto.Name);
        Assert.Equal("Healthy", dto.Status);
        Assert.Equal(1.0, dto.Health);
        Assert.Equal(now, dto.UpdatedAt);
    }

    [Fact]
    public void FromEntity_throws_for_null()
    {
        Assert.Throws<ArgumentNullException>(() => EntitySnapshotDto.FromEntity(null!));
    }
}
