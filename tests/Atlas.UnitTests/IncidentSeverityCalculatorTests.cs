using Atlas.Modules.Incidents;
using Atlas.SharedKernel;

namespace Atlas.UnitTests;

public class IncidentSeverityCalculatorTests
{
    [Fact]
    public void No_affected_entities_is_Informational()
    {
        Assert.Equal(IncidentSeverity.Informational, IncidentSeverityCalculator.Compute([]));
    }

    [Theory]
    [InlineData(0.95, 2, IncidentSeverity.Critical)]
    [InlineData(0.95, 1, IncidentSeverity.High)]
    [InlineData(0.75, 2, IncidentSeverity.High)]
    [InlineData(0.75, 1, IncidentSeverity.Medium)]
    [InlineData(0.5, 1, IncidentSeverity.Low)]
    [InlineData(0.1, 1, IncidentSeverity.Informational)]
    public void Severity_is_driven_by_max_criticality_and_affected_count(double criticality, int affectedCount, IncidentSeverity expected)
    {
        var criticalities = Enumerable.Repeat(new CriticalityScore(criticality), affectedCount).ToList();

        Assert.Equal(expected, IncidentSeverityCalculator.Compute(criticalities));
    }

    [Fact]
    public void Uses_the_maximum_criticality_among_multiple_affected_entities()
    {
        // max criticality 0.95 (not the low 0.2) with 2 affected entities -> Critical.
        var criticalities = new[] { new CriticalityScore(0.2), new CriticalityScore(0.95) };

        Assert.Equal(IncidentSeverity.Critical, IncidentSeverityCalculator.Compute(criticalities));
    }
}
