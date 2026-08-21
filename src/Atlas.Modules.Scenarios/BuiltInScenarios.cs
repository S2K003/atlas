namespace Atlas.Modules.Scenarios;

/// <summary>
/// The 10 built-in scenarios ROADMAP.md's Stage 4 names. NOVA now has six
/// concrete entity types (Stage 11 added TrafficSignal, CommsHub, and
/// PaymentGateway to Stage 5's PowerPlant/PowerGrid/Hospital vertical
/// slice — docs/ARCHITECTURE.md §17). Seven scenarios get real,
/// deterministic behavior built from that roster, including cascading
/// failure through the dependency graph. The remaining three still need
/// entity types that don't exist yet (Road/vehicle entities for Flood,
/// EmergencyDepartment/Patient for Hospital Surge, Warehouse/DeliveryVehicle
/// for Supply Chain Disruption) — registered with real names/descriptions/
/// objectives so the catalog is complete and selectable, but with empty
/// initial conditions: running one currently starts an empty world, which
/// honestly reflects "not modeled yet" rather than faking the scenario out
/// of entities that don't fit it. Revisit as later stages add the entity
/// types each of these actually needs.
///
/// Entity type strings ("PowerPlant", "CommsHub", ...) are literals, not
/// shared constants — this module can't reference Modules.Simulation's
/// concrete entity types directly (Scenarios must stay entity-type-agnostic,
/// see EntityInitialCondition's doc comment).
/// </summary>
public static class BuiltInScenarios
{
    private const string PowerPlantType = "PowerPlant";
    private const string PowerGridType = "PowerGrid";
    private const string HospitalType = "Hospital";
    private const string TrafficSignalType = "TrafficSignal";
    private const string CommsHubType = "CommsHub";
    private const string PaymentGatewayType = "PaymentGateway";

    private const string PlantName = "PowerPlant-01";
    private const string GridName = "PowerGrid-01";
    private const string HospitalName = "Hospital-01";
    private const string TrafficSignalName = "TrafficSignal-01";
    private const string CommsHubName = "CommsHub-01";
    private const string PaymentGatewayName = "PaymentGateway-01";

    /// <summary>
    /// NOVA's full modeled topology since Stage 11: PowerGrid depends on
    /// PowerPlant; CommsHub, TrafficSignal, and Hospital all depend on
    /// PowerGrid; Hospital *also* depends on CommsHub (a real two-dependency
    /// entity — loses coordination even with the lights on); PaymentGateway
    /// depends on CommsHub, not PowerGrid directly, making it a genuine
    /// three-hop chain from PowerPlant. See docs/adr's Stage 11 notes and
    /// each entity type's own doc comment (Atlas.Modules.Simulation.Entities)
    /// for the real-world reasoning behind each edge.
    /// </summary>
    private static readonly DependencyDefinition[] CityDependencies =
    [
        new(GridName, PlantName),
        new(CommsHubName, GridName),
        new(TrafficSignalName, GridName),
        new(HospitalName, GridName),
        new(HospitalName, CommsHubName),
        new(PaymentGatewayName, CommsHubName),
    ];

    private static EntityInitialCondition[] CityEntities(double plantCapacityMegaWatts) =>
    [
        new(PowerPlantType, PlantName, new(0, 0), new Dictionary<string, double> { ["CapacityMegaWatts"] = plantCapacityMegaWatts }),
        new(PowerGridType, GridName, new(0.01, 0.01), new Dictionary<string, double> { ["CapacityMegaWatts"] = plantCapacityMegaWatts }),
        new(CommsHubType, CommsHubName, new(0.015, 0.015), new Dictionary<string, double>()),
        new(TrafficSignalType, TrafficSignalName, new(0.015, 0.005), new Dictionary<string, double>()),
        new(HospitalType, HospitalName, new(0.02, 0.02), new Dictionary<string, double>()),
        new(PaymentGatewayType, PaymentGatewayName, new(0.025, 0.025), new Dictionary<string, double>()),
    ];

    public static readonly Scenario NormalDay = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000001"),
        Name: "Normal Day",
        Description: "Baseline operation across NOVA's full modeled city — power, communications, traffic, healthcare, and payments — all running healthy, nothing scheduled to go wrong.",
        Seed: 1001,
        InitialConditions: CityEntities(500),
        ScheduledEvents: [],
        FailureRules: [],
        Duration: TimeSpan.FromHours(24),
        Objectives: ["No failures occur"],
        Dependencies: CityDependencies);

    public static readonly Scenario PowerGridFailure = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000002"),
        Name: "Power Grid Failure",
        Description: "The plant fails suddenly partway through the run and never recovers on its own — cascades through the grid to communications, traffic, healthcare, and payments over the following ticks.",
        Seed: 1002,
        InitialConditions: CityEntities(500),
        ScheduledEvents: [new ScheduledEvent(TimeSpan.FromSeconds(30), PlantName, ScheduledEventAction.Fail)],
        FailureRules: [],
        Duration: TimeSpan.FromHours(2),
        Objectives: ["Detect the failure", "Restore power before the scenario ends"],
        Dependencies: CityDependencies);

    public static readonly Scenario Heatwave = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000003"),
        Name: "Heatwave",
        Description: "Sustained high demand strains a plant already running under-capacity; it fails a couple of hours in, cascades downstream across the whole city, then recovers — and the cascade reverses.",
        Seed: 1003,
        InitialConditions: CityEntities(300),
        ScheduledEvents:
        [
            new ScheduledEvent(TimeSpan.FromHours(2), PlantName, ScheduledEventAction.Fail),
            new ScheduledEvent(TimeSpan.FromHours(3), PlantName, ScheduledEventAction.BeginRecovery),
            new ScheduledEvent(TimeSpan.FromHours(3.5), PlantName, ScheduledEventAction.CompleteRecovery),
        ],
        FailureRules: [],
        Duration: TimeSpan.FromHours(6),
        Objectives: ["Survive peak demand without an extended outage"],
        Dependencies: CityDependencies);

    public static readonly Scenario UnknownFailure = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000004"),
        Name: "Unknown Failure",
        Description: "A plant fails at a point in the run that isn't a round, predictable number — standing in for a cause not yet diagnosable from the schedule alone.",
        Seed: 1004,
        InitialConditions: CityEntities(500),
        ScheduledEvents: [new ScheduledEvent(TimeSpan.FromMinutes(47), PlantName, ScheduledEventAction.Fail)],
        FailureRules: [],
        Duration: TimeSpan.FromHours(3),
        Objectives: ["Identify the root cause from evidence, not from foreknowledge of the schedule"],
        Dependencies: CityDependencies);

    // --- Stage 11: real content, independent of the power chain. ---

    public static readonly Scenario NetworkOutage = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000008"),
        Name: "Network Outage",
        Description: "CommsHub fails directly — power stays up throughout, so PowerPlant/PowerGrid/TrafficSignal are unaffected, but Hospital (its second real dependency) and PaymentGateway (its only dependency) both go critical. Recovers on its own later in the run.",
        Seed: 1008,
        InitialConditions: CityEntities(500),
        ScheduledEvents:
        [
            // Real-time seconds, not minutes — the simulation clock runs
            // 1:1 with wall-clock time (ISimulationClock/ADR-003), unlike
            // Heatwave/UnknownFailure's deliberately slow-burn, hours-long
            // pacing. These three Stage 11 scenarios are meant to be
            // watched live on the dashboard within a couple of minutes,
            // same fast-demo pacing as Power Grid Failure's 30-second Fail.
            new ScheduledEvent(TimeSpan.FromSeconds(20), CommsHubName, ScheduledEventAction.Fail),
            new ScheduledEvent(TimeSpan.FromSeconds(60), CommsHubName, ScheduledEventAction.BeginRecovery),
            new ScheduledEvent(TimeSpan.FromSeconds(61), CommsHubName, ScheduledEventAction.CompleteRecovery),
        ],
        FailureRules: [],
        Duration: TimeSpan.FromMinutes(5),
        Objectives: ["Recognize this isn't a power failure — the plant and grid never leave Healthy", "Restore connectivity before the scenario ends"],
        Dependencies: CityDependencies);

    public static readonly Scenario MajorTrafficAccident = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000006"),
        Name: "Major Traffic Accident",
        Description: "A signal fails directly at a key intersection. Nothing else in NOVA currently depends on TrafficSignal, so the incident stays contained — a deliberate contrast with the cascading power/comms scenarios, not every failure has to spread.",
        Seed: 1006,
        InitialConditions: CityEntities(500),
        ScheduledEvents:
        [
            new ScheduledEvent(TimeSpan.FromSeconds(10), TrafficSignalName, ScheduledEventAction.Fail),
            new ScheduledEvent(TimeSpan.FromSeconds(40), TrafficSignalName, ScheduledEventAction.BeginRecovery),
            new ScheduledEvent(TimeSpan.FromSeconds(41), TrafficSignalName, ScheduledEventAction.CompleteRecovery),
        ],
        FailureRules: [],
        Duration: TimeSpan.FromMinutes(3),
        Objectives: ["Confirm the incident stays localized", "Restore the signal before the scenario ends"],
        Dependencies: CityDependencies);

    public static readonly Scenario PaymentNetworkFailure = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000007"),
        Name: "Payment Network Failure",
        Description: "The payment gateway degrades on its own — not caused by (and not affecting) power, comms, traffic, or healthcare. Nothing currently depends on PaymentGateway, so this is the end of its own chain, not a cascade source.",
        Seed: 1007,
        InitialConditions: CityEntities(500),
        ScheduledEvents:
        [
            new ScheduledEvent(TimeSpan.FromSeconds(15), PaymentGatewayName, ScheduledEventAction.Fail),
            new ScheduledEvent(TimeSpan.FromSeconds(50), PaymentGatewayName, ScheduledEventAction.BeginRecovery),
            new ScheduledEvent(TimeSpan.FromSeconds(51), PaymentGatewayName, ScheduledEventAction.CompleteRecovery),
        ],
        FailureRules: [],
        Duration: TimeSpan.FromMinutes(5),
        Objectives: ["Confirm commerce is the only affected system", "Restore payment processing before the scenario ends"],
        Dependencies: CityDependencies);

    // --- Not yet modeled: need entity types no stage has built yet. ---

    public static readonly Scenario Flood = new(
        Id: Guid.Parse("10000000-0000-0000-0000-000000000005"),
        Name: "Flood",
        Description: "Rising water disrupts transport and low-lying infrastructure across affected districts. Not yet modeled — needs Road/vehicle entity types beyond the single TrafficSignal Stage 11 added.",
        Seed: 1005,
        InitialConditions: [],
        ScheduledEvents: [],
        FailureRules: [],
        Duration: TimeSpan.FromHours(12),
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
        Description: "A warehouse or delivery bottleneck ripples through commerce fulfillment. Not yet modeled — needs Commerce entity types (Warehouse, DeliveryVehicle) beyond the PaymentGateway Stage 11 added.",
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
