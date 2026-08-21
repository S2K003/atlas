using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Events;

/// <summary>docs/DOMAIN_SPEC.md Energy events. Emitted once per tick a healthy PowerPlant is generating.</summary>
public sealed record PowerGeneratedEvent(EventEnvelope Envelope, Guid PowerPlantId, double MegaWatts) : IDomainEvent;
