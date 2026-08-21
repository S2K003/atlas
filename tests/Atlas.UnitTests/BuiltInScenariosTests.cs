using Atlas.Modules.Scenarios;

namespace Atlas.UnitTests;

public class BuiltInScenariosTests
{
    [Fact]
    public void All_contains_the_ten_scenarios_ROADMAP_names()
    {
        Assert.Equal(10, BuiltInScenarios.All.Count);
    }

    [Fact]
    public void Every_scenario_has_a_unique_Id()
    {
        var ids = BuiltInScenarios.All.Select(scenario => scenario.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());
    }

    [Fact]
    public void Every_scenario_has_a_unique_Name()
    {
        var names = BuiltInScenarios.All.Select(scenario => scenario.Name).ToList();
        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Theory]
    [InlineData("Normal Day")]
    [InlineData("Power Grid Failure")]
    [InlineData("Heatwave")]
    [InlineData("Unknown Failure")]
    [InlineData("Network Outage")] // Stage 11: CommsHub, real content
    [InlineData("Major Traffic Accident")] // Stage 11: TrafficSignal, real content
    [InlineData("Payment Network Failure")] // Stage 11: PaymentGateway, real content
    public void Modeled_scenarios_have_real_initial_conditions(string name)
    {
        var scenario = Assert.Single(BuiltInScenarios.All, s => s.Name == name);
        Assert.NotEmpty(scenario.InitialConditions);
    }

    [Theory]
    [InlineData("Flood")]
    [InlineData("Hospital Surge")]
    [InlineData("Supply Chain Disruption")]
    public void Not_yet_modeled_scenarios_are_honestly_empty_not_faked(string name)
    {
        var scenario = Assert.Single(BuiltInScenarios.All, s => s.Name == name);
        Assert.Empty(scenario.InitialConditions);
        Assert.Empty(scenario.ScheduledEvents);
    }

    [Theory]
    [InlineData("Network Outage", "CommsHub-01")]
    [InlineData("Major Traffic Accident", "TrafficSignal-01")]
    [InlineData("Payment Network Failure", "PaymentGateway-01")]
    public void Newly_modeled_scenarios_schedule_a_direct_failure_against_their_own_entity(string name, string expectedTargetEntityName)
    {
        var scenario = Assert.Single(BuiltInScenarios.All, s => s.Name == name);

        Assert.Contains(scenario.ScheduledEvents, e => e.TargetEntityName == expectedTargetEntityName && e.Action == ScheduledEventAction.Fail);
    }

    [Fact]
    public void Every_scenario_has_a_positive_seed_and_duration()
    {
        foreach (var scenario in BuiltInScenarios.All)
        {
            Assert.True(scenario.Seed > 0, $"{scenario.Name} has a non-positive seed.");
            Assert.True(scenario.Duration > TimeSpan.Zero, $"{scenario.Name} has a non-positive duration.");
        }
    }
}
