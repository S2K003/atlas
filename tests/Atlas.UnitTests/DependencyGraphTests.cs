using Atlas.Modules.Simulation;

namespace Atlas.UnitTests;

public class DependencyGraphTests
{
    private static readonly Guid Plant = Guid.NewGuid();
    private static readonly Guid Grid = Guid.NewGuid();
    private static readonly Guid Hospital = Guid.NewGuid();

    private static DependencyGraph LinearChain()
    {
        var graph = new DependencyGraph();
        graph.AddDependency(dependent: Grid, dependsOn: Plant);
        graph.AddDependency(dependent: Hospital, dependsOn: Grid);
        return graph;
    }

    [Fact]
    public void AddDependency_rejects_self_dependency()
    {
        var graph = new DependencyGraph();
        Assert.Throws<ArgumentException>(() => graph.AddDependency(Plant, Plant));
    }

    [Fact]
    public void GetDirectDependents_returns_only_immediate_dependents()
    {
        var graph = LinearChain();

        Assert.Equal([Grid], graph.GetDirectDependents(Plant));
        Assert.Equal([Hospital], graph.GetDirectDependents(Grid));
        Assert.Empty(graph.GetDirectDependents(Hospital));
    }

    [Fact]
    public void GetDirectDependencies_returns_only_immediate_dependencies()
    {
        var graph = LinearChain();

        Assert.Empty(graph.GetDirectDependencies(Plant));
        Assert.Equal([Plant], graph.GetDirectDependencies(Grid));
        Assert.Equal([Grid], graph.GetDirectDependencies(Hospital));
    }

    [Fact]
    public void GetAllDownstream_is_transitive()
    {
        var graph = LinearChain();

        var downstream = graph.GetAllDownstream(Plant);

        Assert.Equal(2, downstream.Count);
        Assert.Contains(Grid, downstream);
        Assert.Contains(Hospital, downstream);
    }

    [Fact]
    public void GetAllUpstream_is_transitive()
    {
        var graph = LinearChain();

        var upstream = graph.GetAllUpstream(Hospital);

        Assert.Equal(2, upstream.Count);
        Assert.Contains(Grid, upstream);
        Assert.Contains(Plant, upstream);
    }

    [Fact]
    public void Every_node_in_a_linear_chain_is_a_single_point_of_failure_for_its_descendants()
    {
        var graph = LinearChain();

        Assert.True(graph.IsSinglePointOfFailureFor(Plant, Grid));
        Assert.True(graph.IsSinglePointOfFailureFor(Plant, Hospital));
        Assert.True(graph.IsSinglePointOfFailureFor(Grid, Hospital));
    }

    [Fact]
    public void An_entity_is_never_a_single_point_of_failure_for_itself_or_something_it_doesnt_depend_on()
    {
        var graph = LinearChain();

        Assert.False(graph.IsSinglePointOfFailureFor(Plant, Plant));
        Assert.False(graph.IsSinglePointOfFailureFor(Hospital, Plant)); // wrong direction
        Assert.False(graph.IsSinglePointOfFailureFor(Grid, Plant)); // Plant doesn't depend on Grid
    }

    [Fact]
    public void An_alternative_path_means_no_single_point_of_failure()
    {
        var graph = new DependencyGraph();
        var backupPlant = Guid.NewGuid();
        graph.AddDependency(dependent: Grid, dependsOn: Plant);
        graph.AddDependency(dependent: Grid, dependsOn: backupPlant); // redundant power source
        graph.AddDependency(dependent: Hospital, dependsOn: Grid);

        Assert.False(graph.IsSinglePointOfFailureFor(Plant, Grid));
        Assert.False(graph.IsSinglePointOfFailureFor(Plant, Hospital));
        // Grid itself is still the only path to Hospital.
        Assert.True(graph.IsSinglePointOfFailureFor(Grid, Hospital));
    }

    [Fact]
    public void FindSinglePointsOfFailure_returns_every_critical_node_in_a_linear_chain()
    {
        var graph = LinearChain();

        var spofs = graph.FindSinglePointsOfFailure();

        Assert.Equal(2, spofs.Count);
        Assert.Contains(Plant, spofs);
        Assert.Contains(Grid, spofs);
        Assert.DoesNotContain(Hospital, spofs); // nothing depends on Hospital
    }
}
