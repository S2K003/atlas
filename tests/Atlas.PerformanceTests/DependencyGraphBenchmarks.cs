using Atlas.Modules.Simulation;
using BenchmarkDotNet.Attributes;

namespace Atlas.PerformanceTests;

/// <summary>
/// Benchmarks <see cref="DependencyGraph.FindSinglePointsOfFailure"/> and
/// <see cref="DependencyGraph.GetAllDownstream"/> against a straight
/// dependency chain (A→B→C→…) rather than NOVA's real 6-node city:
/// SimulationTickBenchmarks already covers the real city's actual size,
/// so this one instead asks the question the real city is too small to
/// answer — how does each algorithm scale as the graph grows? A chain is
/// deliberately the *worst* case for <see cref="DependencyGraph.IsSinglePointOfFailureFor"/>:
/// every single node genuinely is a SPOF for every node downstream of it
/// (no alternative path ever exists), so <see cref="DependencyGraph.FindSinglePointsOfFailure"/>
/// does the maximum possible number of BFS traversals for a graph of
/// that size, not the minimum.
/// </summary>
[MemoryDiagnoser]
public class DependencyGraphBenchmarks
{
    /// <summary>
    /// NOVA's own city (<c>BuiltInScenarios.CityEntities</c>) has 6
    /// entities today; 12 stands in for "roughly double NOVA, still a
    /// plausible near-term size" — 60 and 150 are deliberately far beyond
    /// anything the product actually has, to show the trend, not to
    /// simulate a real scenario (see this class's own doc comment).
    /// </summary>
    [Params(12, 60, 150)]
    public int NodeCount { get; set; }

    private DependencyGraph _graph = null!;
    private Guid _rootId;

    [GlobalSetup]
    public void SetUp()
    {
        _graph = new DependencyGraph();
        var ids = new Guid[NodeCount];
        for (var i = 0; i < NodeCount; i++)
        {
            ids[i] = Guid.NewGuid();
        }

        for (var i = 1; i < NodeCount; i++)
        {
            _graph.AddDependency(dependent: ids[i], dependsOn: ids[i - 1]); // ids[i] needs ids[i - 1]
        }

        _rootId = ids[0];
    }

    [Benchmark(Description = "GetAllDownstream() from the chain's root")]
    public int GetAllDownstream_FromRoot() => _graph.GetAllDownstream(_rootId).Count;

    [Benchmark(Description = "FindSinglePointsOfFailure() over the whole chain")]
    public int FindSinglePointsOfFailure_WholeChain() => _graph.FindSinglePointsOfFailure().Count;
}
