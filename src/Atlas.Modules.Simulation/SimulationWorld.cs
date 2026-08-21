using Atlas.Modules.Scenarios;
using Atlas.Modules.Simulation.Entities;
using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation;

/// <summary>
/// The aggregate root the tick loop mutates: entity state + the
/// dependency graph + the clock + the PRNG (docs/ARCHITECTURE.md §9).
/// Stage 8's what-if branching works by cloning this aggregate (ADR-010,
/// <see cref="Clone"/>) — the reason this stays a single cohesive root
/// rather than scattered mutable state.
///
/// Entities are processed in insertion order, never in parallel and never
/// via a data structure whose iteration order isn't guaranteed (e.g. a
/// plain <see cref="Dictionary{TKey,TValue}"/>) — required for the
/// determinism contract in ADR-009.
///
/// Implements the full tick algorithm from docs/ARCHITECTURE.md §9: (1)
/// apply due scheduled events, (2) run each tickable entity's own update,
/// (3) propagate state changes one hop along the dependency graph — then
/// always emits a <see cref="WorldTickedEvent"/> so any module needing a
/// reliable per-tick pulse (Modules.Incidents' time-based detection rule)
/// has one. A step 0 precedes all of this — announcing (via
/// <see cref="EntityRegisteredEvent"/>) any entity not yet announced —
/// added in Stage 7 for replay's sake (see that event's own doc comment)
/// and not part of §9's original numbering; every entity is announced
/// on the very first tick today, since nothing adds one mid-run yet.
///
/// Step 3 cascades whatever changed state as of the *end of the previous
/// tick*, not this one — every hop, including the first, takes exactly
/// one tick to propagate. A four-entity chain therefore takes four ticks
/// to fully settle after its root cause, uniformly (see
/// <see cref="ICascadeReactive"/>'s doc comment). Reactions produced by
/// step 3 itself are recorded for the *next* tick to cascade further, not
/// re-scanned the same tick — that's what keeps propagation bounded and
/// is what makes a long chain visibly, testably cascade over multiple
/// ticks instead of collapsing instantly.
///
/// <paramref name="scenario"/> is optional and defaults to null so
/// existing callers (and Stage 2's tests) that just want raw tick
/// mechanics, without a scenario attached, keep working unchanged.
/// </summary>
public sealed class SimulationWorld
{
    private readonly List<ISimulatedEntity> _entities = [];
    private readonly IReadOnlyList<ScheduledEvent> _scheduledEvents;
    private readonly TimeSpan? _duration;
    private TimeSpan _elapsedSinceStart = TimeSpan.Zero;
    private int _nextScheduledEventIndex;

    /// <summary>Stage 8's what-if interventions (<see cref="ApplyIntervention"/>) — kept separate from <see cref="_scheduledEvents"/> so applying one never mutates the Scenario-derived schedule shared across sibling branches cloned from the same point.</summary>
    private readonly List<ScheduledEvent> _interventionEvents = [];
    private int _nextInterventionEventIndex;

    /// <summary>Entities that changed state as of the end of the *previous* tick — what this tick's step 3 cascades from. Populated at the end of each Tick() call from that tick's own events (steps 1+2+3 combined), so a cascade reaction is itself eligible to cascade further, one tick later.</summary>
    private IReadOnlyList<(Guid EntityId, EntityState NewState)> _pendingCascadeSources = [];

    /// <summary>Entities <see cref="EntityRegisteredEvent"/> has already been emitted for — see step 0 in <see cref="Tick"/>.</summary>
    private readonly HashSet<Guid> _announcedEntityIds = [];

    public SimulationWorld(ISimulationClock clock, IDeterministicRandom random, Scenario? scenario = null, DependencyGraph? dependencyGraph = null)
    {
        Clock = clock;
        Random = random;
        Scenario = scenario;
        DependencyGraph = dependencyGraph ?? new DependencyGraph();
        _scheduledEvents = scenario is null
            ? []
            : [.. scenario.ScheduledEvents.OrderBy(scheduledEvent => scheduledEvent.OccursAfter)];
        _duration = scenario?.Duration;
    }

    /// <summary>
    /// Identifies this one run for Stage 7's durable event log (<see cref="Infrastructure.EventLogEntry"/>)
    /// and replay — every event this world's tick loop produces is tagged
    /// with it. Deliberately <see cref="Guid.NewGuid"/>, not <see cref="Random"/>
    /// (ADR-009's determinism rule doesn't apply): this is "downstream
    /// bookkeeping" identifying *this particular invocation*, the same
    /// category as a custom Scenario's Id or an Incident's Id, not
    /// simulation output. Two runs of the same seed should be able to get
    /// different RunIds — they really are two separate runs, worth
    /// telling apart in a replay run list, even though everything else
    /// about their event streams matches bit-for-bit.
    /// </summary>
    public Guid RunId { get; } = Guid.NewGuid();

    public ISimulationClock Clock { get; }

    public IDeterministicRandom Random { get; }

    public Scenario? Scenario { get; }

    public DependencyGraph DependencyGraph { get; }

    public IReadOnlyList<ISimulatedEntity> Entities => _entities;

    /// <summary>True once simulated time since this world was created has reached the scenario's Duration. A complete world isn't auto-reset — see SimulationTickService, which stops ticking it.</summary>
    public bool IsComplete => _duration is { } duration && _elapsedSinceStart >= duration;

    public void AddEntity(ISimulatedEntity entity) => _entities.Add(entity);

    /// <summary>
    /// Layers one additional scheduled action onto this world — Stage 8's
    /// what-if mechanism (ADR-010) for applying a hypothetical
    /// intervention to one branch without mutating its Scenario's own
    /// <see cref="Simulation.Scenario.ScheduledEvents"/> (shared,
    /// immutable, and possibly still in use by sibling branches cloned
    /// from the same point). Unlike a Scenario's own scheduled events,
    /// <paramref name="relativeDelay"/> is relative to *now* (this
    /// world's current elapsed time), not scenario start — a caller
    /// reasoning about "what if we acted now" shouldn't need to know how
    /// much simulated time has already elapsed to express that.
    /// </summary>
    public void ApplyIntervention(string targetEntityName, ScheduledEventAction action, TimeSpan relativeDelay)
    {
        if (string.IsNullOrWhiteSpace(targetEntityName))
        {
            throw new ArgumentException("Target entity name must not be empty.", nameof(targetEntityName));
        }

        if (relativeDelay < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(relativeDelay), relativeDelay, "An intervention can't be scheduled in the past.");
        }

        _interventionEvents.Add(new ScheduledEvent(_elapsedSinceStart + relativeDelay, targetEntityName, action));
        _interventionEvents.Sort((a, b) => a.OccursAfter.CompareTo(b.OccursAfter));
    }

    /// <summary>
    /// A full, independent copy of this world's exact current state —
    /// every entity (<see cref="ISimulatedEntity.Clone"/>), the
    /// dependency graph, and cascade/announcement bookkeeping — with its
    /// own forked PRNG (<see cref="IDeterministicRandom.Fork"/>, so
    /// branches' randomness never overlaps) and its own <see cref="RunId"/>
    /// (a genuinely distinct run, same reasoning as <see cref="RunId"/>'s
    /// own doc comment). Stage 8's branch-cloning mechanism (ADR-010).
    ///
    /// <paramref name="clock"/> is supplied by the caller rather than
    /// derived automatically from this world's own <see cref="Clock"/>:
    /// a what-if branch that's about to be ticked forward in a tight
    /// synchronous loop needs a <see cref="FixedStepSimulationClock"/>
    /// (its own doc comment explains why), not a wall-clock-based one — a
    /// hypothetical future caller wanting a branch that behaves like a
    /// normal live world could pass a fresh <see cref="SimulationClock"/>
    /// started at <c>Clock.UtcNow</c> instead.
    /// </summary>
    public SimulationWorld Clone(ISimulationClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);

        var clone = new SimulationWorld(clock, Random.Fork(), Scenario, DependencyGraph.Clone());

        foreach (var entity in _entities)
        {
            clone._entities.Add(entity.Clone());
        }

        clone._elapsedSinceStart = _elapsedSinceStart;
        clone._nextScheduledEventIndex = _nextScheduledEventIndex;
        clone._pendingCascadeSources = _pendingCascadeSources;
        clone._announcedEntityIds.UnionWith(_announcedEntityIds);
        clone._interventionEvents.AddRange(_interventionEvents);
        clone._nextInterventionEventIndex = _nextInterventionEventIndex;

        return clone;
    }

    /// <summary>Advances the clock one tick and runs the full algorithm described in this type's doc comment. Returns every event produced, in the order produced.</summary>
    public IReadOnlyList<IDomainEvent> Tick()
    {
        using var activity = SimulationTelemetry.ActivitySource.StartActivity("simulation.tick");
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        var elapsed = Clock.Tick();
        _elapsedSinceStart += elapsed;
        var now = Clock.UtcNow;
        var events = new List<IDomainEvent>();

        // Step 0: announce any entities added since the last tick (today
        // that's only ever the initial roster, added by ScenarioRunner
        // before the first Tick() call — nothing adds an entity mid-run
        // yet). This is what lets replay (Stage 7) reconstruct an entity
        // that never changes state at all, which never produces an
        // EntityStateChangedEvent of its own.
        foreach (var entity in _entities)
        {
            if (_announcedEntityIds.Add(entity.Id))
            {
                var registeredEnvelope = SimulationEventEnvelopeFactory.CreateRoot(Random, now, "entity.registered", nameof(SimulationWorld));
                events.Add(new EntityRegisteredEvent(registeredEnvelope, entity.Id, entity.Type, entity.Name, entity.Criticality));
            }
        }

        // Step 1: apply due scheduled events — the Scenario's own, plus
        // any Stage 8 what-if interventions layered on afterward
        // (ApplyIntervention). Two separate lists/indices so applying an
        // intervention never touches the Scenario-derived schedule a
        // sibling branch cloned from the same point still has to run.
        while (_nextScheduledEventIndex < _scheduledEvents.Count && _scheduledEvents[_nextScheduledEventIndex].OccursAfter <= _elapsedSinceStart)
        {
            ApplyScheduledEvent(_scheduledEvents[_nextScheduledEventIndex], now, events);
            _nextScheduledEventIndex++;
        }

        while (_nextInterventionEventIndex < _interventionEvents.Count && _interventionEvents[_nextInterventionEventIndex].OccursAfter <= _elapsedSinceStart)
        {
            ApplyScheduledEvent(_interventionEvents[_nextInterventionEventIndex], now, events);
            _nextInterventionEventIndex++;
        }

        // Step 2: each tickable entity's own per-tick update.
        foreach (var entity in _entities)
        {
            if (entity is ISimulationTickable tickable)
            {
                events.AddRange(tickable.Tick(elapsed, Random, now));
            }
        }

        // Step 3: propagate exactly one hop along the dependency graph —
        // cascading from what changed as of *last* tick, not this one
        // (see this type's doc comment for why: it's what makes a chain
        // longer than two entities actually keep propagating instead of
        // silently stopping after the first hop).
        foreach (var (changedEntityId, newState) in _pendingCascadeSources)
        {
            foreach (var dependentId in DependencyGraph.GetDirectDependents(changedEntityId))
            {
                if (_entities.FirstOrDefault(entity => entity.Id == dependentId) is ICascadeReactive reactive)
                {
                    events.AddRange(reactive.ReactToUpstreamChange(changedEntityId, newState, Random, now));
                }
            }
        }

        // Record everything that changed this tick (steps 1+2+3 combined)
        // for the *next* tick's step 3 to cascade from.
        _pendingCascadeSources = [.. events.OfType<EntityStateChangedEvent>().Select(e => (e.EntityId, e.NewState))];

        events.Add(new WorldTickedEvent(SimulationEventEnvelopeFactory.CreateRoot(Random, now, "simulation.world.ticked", nameof(SimulationWorld))));

        stopwatch.Stop();
        SimulationTelemetry.TickDuration.Record(stopwatch.Elapsed.TotalMilliseconds);
        activity?.SetTag("atlas.entity_count", _entities.Count);
        activity?.SetTag("atlas.events_produced", events.Count);

        return events;
    }

    private void ApplyScheduledEvent(ScheduledEvent scheduledEvent, DateTimeOffset now, List<IDomainEvent> events)
    {
        var target = _entities.FirstOrDefault(entity => entity.Name == scheduledEvent.TargetEntityName)
            ?? throw new InvalidOperationException($"Scheduled event targets unknown entity '{scheduledEvent.TargetEntityName}'.");

        // Stage 11: any IFailable entity, not just PowerPlant — CommsHub,
        // TrafficSignal, and PaymentGateway all support direct scenario-
        // scripted failure now too. PowerGrid/Hospital still only ever
        // react to cascades (ICascadeReactive), never to a schedule
        // directly — that's a deliberate scoping, not an oversight.
        if (target is not IFailable failable)
        {
            throw new NotSupportedException($"Entity '{target.Name}' ({target.Type}) does not support scheduled actions yet.");
        }

        switch (scheduledEvent.Action)
        {
            case ScheduledEventAction.Fail:
                events.AddRange(failable.Fail(Random, now));
                break;
            case ScheduledEventAction.BeginRecovery:
                events.AddRange(failable.BeginRecovery(Random, now));
                break;
            case ScheduledEventAction.CompleteRecovery:
                events.AddRange(failable.CompleteRecovery(Random, now));
                break;
            default:
                throw new NotSupportedException($"Unknown scheduled event action '{scheduledEvent.Action}'.");
        }
    }
}
