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
    public void Energy_domain_scenarios_have_real_initial_conditions(string name)
    {
        var scenario = Assert.Single(BuiltInScenarios.All, s => s.Name == name);
        Assert.NotEmpty(scenario.InitialConditions);
    }

    [Theory]
    [InlineData("Flood")]
    [InlineData("Major Traffic Accident")]
    [InlineData("Payment Network Failure")]
    [InlineData("Network Outage")]
    [InlineData("Hospital Surge")]
    [InlineData("Supply Chain Disruption")]
    public void Not_yet_modeled_scenarios_are_honestly_empty_not_faked(string name)
    {
        var scenario = Assert.Single(BuiltInScenarios.All, s => s.Name == name);
        Assert.Empty(scenario.InitialConditions);
        Assert.Empty(scenario.ScheduledEvents);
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
