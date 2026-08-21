namespace Atlas.Modules.Simulation;

/// <summary>
/// Forward/reverse traversal and single-point-of-failure identification
/// over entities' dependency edges (docs/ARCHITECTURE.md §5, §9).
/// Edges are directed: <see cref="AddDependency"/>(dependent, dependsOn)
/// records that <c>dependent</c> needs <c>dependsOn</c> to function.
/// <see cref="GetDirectDependents"/> answers "what breaks if this
/// breaks"; <see cref="GetDirectDependencies"/> answers "what does this
/// need to keep working".
/// </summary>
public sealed class DependencyGraph
{
    private readonly List<(Guid DependsOn, Guid Dependent)> _edges = [];

    public void AddDependency(Guid dependent, Guid dependsOn)
    {
        if (dependent == dependsOn)
        {
            throw new ArgumentException("An entity cannot depend on itself.", nameof(dependsOn));
        }

        _edges.Add((dependsOn, dependent));
    }

    /// <summary>An independent copy of this graph's edges — Stage 8's branch cloning (ADR-010). Mutating the clone (or the original) afterward doesn't affect the other.</summary>
    public DependencyGraph Clone()
    {
        var clone = new DependencyGraph();
        clone._edges.AddRange(_edges);
        return clone;
    }

    public IReadOnlyList<Guid> GetDirectDependents(Guid entityId) =>
        [.. _edges.Where(edge => edge.DependsOn == entityId).Select(edge => edge.Dependent).Distinct()];

    public IReadOnlyList<Guid> GetDirectDependencies(Guid entityId) =>
        [.. _edges.Where(edge => edge.Dependent == entityId).Select(edge => edge.DependsOn).Distinct()];

    /// <summary>Every entity that transitively depends on <paramref name="entityId"/> — what's affected if it fails, however many hops away.</summary>
    public IReadOnlyList<Guid> GetAllDownstream(Guid entityId) => Traverse(entityId, GetDirectDependents);

    /// <summary>Every entity <paramref name="entityId"/> transitively depends on.</summary>
    public IReadOnlyList<Guid> GetAllUpstream(Guid entityId) => Traverse(entityId, GetDirectDependencies);

    /// <summary>
    /// True if removing <paramref name="candidate"/> from the graph would
    /// leave <paramref name="target"/> unreachable from every source node
    /// (an entity nothing else feeds into) — i.e. <paramref name="candidate"/>
    /// is a single point of failure for <paramref name="target"/>.
    /// </summary>
    public bool IsSinglePointOfFailureFor(Guid candidate, Guid target)
    {
        if (candidate == target || !GetAllUpstream(target).Contains(candidate))
        {
            return false;
        }

        foreach (var source in GetSourceNodes())
        {
            if (source != candidate && IsReachableExcluding(source, target, candidate))
            {
                return false; // an alternative path exists
            }
        }

        return true;
    }

    /// <summary>
    /// Every entity that's a single point of failure for at least one
    /// other entity in the graph — docs/ARCHITECTURE.md §5's
    /// "critical-node/SPOF identification". Benchmarked (Stage 13,
    /// docs/PERFORMANCE.md) at close to O(n³) on a worst-case chain
    /// topology — irrelevant at NOVA's real 6-entity size (microseconds)
    /// but worth knowing if a future stage grows the entity roster
    /// substantially; deliberately not rewritten now (CLAUDE.md: no fix
    /// without a demonstrated problem).
    /// </summary>
    public IReadOnlyList<Guid> FindSinglePointsOfFailure()
    {
        var allNodes = _edges.SelectMany(edge => (Guid[])[edge.DependsOn, edge.Dependent]).Distinct();
        return [.. allNodes.Where(candidate => GetAllDownstream(candidate).Any(target => IsSinglePointOfFailureFor(candidate, target)))];
    }

    private IReadOnlyList<Guid> GetSourceNodes()
    {
        var dependents = _edges.Select(edge => edge.Dependent).ToHashSet();
        return [.. _edges.Select(edge => edge.DependsOn).Distinct().Where(id => !dependents.Contains(id))];
    }

    private bool IsReachableExcluding(Guid from, Guid to, Guid excluded)
    {
        if (from == excluded)
        {
            return false;
        }

        var visited = new HashSet<Guid> { from };
        var queue = new Queue<Guid>();
        queue.Enqueue(from);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            if (current == to)
            {
                return true;
            }

            foreach (var next in GetDirectDependents(current))
            {
                if (next != excluded && visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return false;
    }

    private static IReadOnlyList<Guid> Traverse(Guid start, Func<Guid, IReadOnlyList<Guid>> neighbors)
    {
        var visited = new HashSet<Guid>();
        var queue = new Queue<Guid>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var next in neighbors(current))
            {
                if (visited.Add(next))
                {
                    queue.Enqueue(next);
                }
            }
        }

        return [.. visited];
    }
}
