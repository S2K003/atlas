namespace Atlas.Modules.Scenarios;

/// <summary>
/// The 10 built-in scenarios ROADMAP.md's Stage 4 names. Honest about
/// what's currently modeled: NOVA has three concrete entity types now
/// (PowerPlant, PowerGrid, Hospital — docs/ARCHITECTURE.md §17's
/// vertical slice, completed in Stage 5). Four scenarios that are
/// genuinely energy-domain events get real, distinct, deterministic
/// behavior built from that chain, including cascading failure through
/// the dependency graph (Stage 5). The other six need entity types that
/// still don't exist (TrafficSignal, PaymentGateway, Router/Network,
/// Warehouse) — they're registered with real names/descriptions/
/// objectives so the catalog is complete and selectable, but with empty
/// initial conditions: running one currently starts an empty world,
/// which honestly reflects "not modeled yet" rather than faking a
/// traffic accident out of a power plant. Revisit as later stages add
/// the entity types each of these actually needs.
///
/// Entity type strings ("PowerPlant", "PowerGrid", "Hospital") are
/// literals, not shared constants — this module can't reference
/// Modules.Simulation's concrete entity types directly (Scenarios must
/// stay entity-type-agnostic, see EntityInitialCondition's doc comment).
/// </summary>
public static class BuiltInScenarios
{
    private const string PowerPlantType = "PowerPlant";
    private const string PowerGridType = "PowerGrid";
    private const string HospitalType = "Hospital";

    private const string PlantName = "PowerPlant-01";
    private const string GridName = "PowerGrid-01";
    private const string HospitalName = "Hospital-01";

    /// <summary>The vertical slice's topology (docs/ARCHITECTURE.md §17): PowerGrid depends on PowerPlant, Hospital depends on PowerGrid.</summary>
    private static readonly DependencyDefinition[] VerticalSliceDependencies =
    [
        new(GridName, PlantName),
        new(HospitalName, GridName),
    ];

    private static EntityInitialCondition[] VerticalSliceEntities(double plantCapacityMegaWatts) =>
    [
        new(PowerPlantType, PlantName, new(0, 0), new Dictionary<string, double> { ["CapacityMegaWatts"] = plantCapacityMegaWatts }),
        new(PowerGridType, GridName, new(0.01, 0.01), new Dictionary<string, double> { ["CapacityMegaWatts"] = plantCapacityMegaWatts }),
        new(HospitalType, HospitalName, new(0.02, 0.02), new Dictionary<string, double>()),
    ];

    public static readonly Scenario NormalDay = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000001"),
        Name: "Normal Day",
        Description: "Baseline operation — PowerPlant -> PowerGrid -> Hospital, all running healthy, nothing scheduled to go wrong.",
        Seed: 1001,
        InitialConditions: VerticalSliceEntities(500),
        ScheduledEvents: [],
        FailureRules: [],
        Duration: TimeSpan.FromHours(24),
        Objectives: ["No failures occur"],
        Dependencies: VerticalSliceDependencies);

    public static readonly Scenario PowerGridFailure = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000002"),
        Name: "Power Grid Failure",
        Description: "The plant fails suddenly partway through the run and never recovers on its own — cascades through the grid to the hospital over the following ticks.",
        Seed: 1002,
        InitialConditions: VerticalSliceEntities(500),
        ScheduledEvents: [new ScheduledEvent(TimeSpan.FromSeconds(30), PlantName, ScheduledEventAction.Fail)],
        FailureRules: [],
        Duration: TimeSpan.FromHours(2),
        Objectives: ["Detect the failure", "Restore power before the scenario ends"],
        Dependencies: VerticalSliceDependencies);

    public static readonly Scenario Heatwave = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000003"),
        Name: "Heatwave",
        Description: "Sustained high demand strains a plant already running under-capacity; it fails a couple of hours in, cascades downstream, then recovers — and the cascade reverses.",
        Seed: 1003,
        InitialConditions: VerticalSliceEntities(300),
        ScheduledEvents:
        [
            new ScheduledEvent(TimeSpan.FromHours(2), PlantName, ScheduledEventAction.Fail),
            new ScheduledEvent(TimeSpan.FromHours(3), PlantName, ScheduledEventAction.BeginRecovery),
            new ScheduledEvent(TimeSpan.FromHours(3.5), PlantName, ScheduledEventAction.CompleteRecovery),
        ],
        FailureRules: [],
        Duration: TimeSpan.FromHours(6),
        Objectives: ["Survive peak demand without an extended outage"],
        Dependencies: VerticalSliceDependencies);

    public static readonly Scenario UnknownFailure = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000004"),
        Name: "Unknown Failure",
        Description: "A plant fails at a point in the run that isn't a round, predictable number — standing in for a cause not yet diagnosable from the schedule alone.",
        Seed: 1004,
        InitialConditions: VerticalSliceEntities(500),
        ScheduledEvents: [new ScheduledEvent(TimeSpan.FromMinutes(47), PlantName, ScheduledEventAction.Fail)],
        FailureRules: [],
        Duration: TimeSpan.FromHours(3),
        Objectives: ["Identify the root cause from evidence, not from foreknowledge of the schedule"],
        Dependencies: VerticalSliceDependencies);

    // --- Not yet modeled: need entity types no stage has built yet. ---

    public static readonly Scenario Flood = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000005"),
        Name: "Flood",
        Description: "Rising water disrupts transport and low-lying infrastructure across affected districts. Not yet modeled — needs Transport entity types.",
        Seed: 1005,
        InitialConditions: [],
        ScheduledEvents: [],
        FailureRules: [],
        Duration: TimeSpan.FromHours(12),
        Objectives: ["Not yet modeled — see Description"]);

    public static readonly Scenario MajorTrafficAccident = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000006"),
        Name: "Major Traffic Accident",
        Description: "A major incident blocks a key road, cascading into transit delays and emergency response load. Not yet modeled — needs Transport entity types (Road, TrafficSignal).",
        Seed: 1006,
        InitialConditions: [],
        ScheduledEvents: [],
        FailureRules: [],
        Duration: TimeSpan.FromHours(4),
        Objectives: ["Not yet modeled — see Description"]);

    public static readonly Scenario PaymentNetworkFailure = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000007"),
        Name: "Payment Network Failure",
        Description: "The payment gateway degrades, backing up orders across commerce. Not yet modeled — needs Commerce entity types (PaymentGateway, Order).",
        Seed: 1007,
        InitialConditions: [],
        ScheduledEvents: [],
        FailureRules: [],
        Duration: TimeSpan.FromHours(2),
        Objectives: ["Not yet modeled — see Description"]);

    public static readonly Scenario NetworkOutage = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000008"),
        Name: "Network Outage",
        Description: "A core network link goes down, degrading every service that depends on it. Not yet modeled — needs Communications entity types (Network, Router, Service).",
        Seed: 1008,
        InitialConditions: [],
        ScheduledEvents: [],
        FailureRules: [],
        Duration: TimeSpan.FromHours(1),
        Objectives: ["Not yet modeled — see Description"]);

    public static readonly Scenario HospitalSurge = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000009"),
        Name: "Hospital Surge",
        Description: "A sudden spike in patient arrivals pushes emergency departments toward capacity. Not yet modeled — needs richer Healthcare entity types (EmergencyDepartment, Patient) beyond the minimal Hospital entity Stage 5 added.",
        Seed: 1009,
        InitialConditions: [],
        ScheduledEvents: [],
        FailureRules: [],
        Duration: TimeSpan.FromHours(8),
        Objectives: ["Not yet modeled — see Description"]);

    public static readonly Scenario SupplyChainDisruption = new(
        Id: Guid.Parse("10000000-0000-0000-0000-00000000000a"),
        Name: "Supply Chain Disruption",
        Description: "A warehouse or delivery bottleneck ripples through commerce fulfillment. Not yet modeled — needs Commerce entity types (Warehouse, DeliveryVehicle).",
        Seed: 1010,
        InitialConditions: [],
        ScheduledEvents: [],
        FailureRules: [],
        Duration: TimeSpan.FromHours(24),
        Objectives: ["Not yet modeled — see Description"]);

    public static IReadOnlyList<Scenario> All { get; } =
    [
        NormalDay,
        PowerGridFailure,
        Heatwave,
        UnknownFailure,
        Flood,
        MajorTrafficAccident,
        PaymentNetworkFailure,
        NetworkOutage,
        HospitalSurge,
        SupplyChainDisruption,
    ];
}
