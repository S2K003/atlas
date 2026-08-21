namespace Atlas.SharedKernel;

/// <summary>
/// Published once per simulation tick, always — regardless of whether
/// anything else happened. The reliable "a tick occurred" pulse that any
/// module needing a time-based check (e.g. Modules.Incidents' "been in a
/// bad state for >= N ticks" rule) can subscribe to, instead of inferring
/// tick boundaries from entity-specific events that don't fire every tick.
/// </summary>
public sealed record WorldTickedEvent(EventEnvelope Envelope) : IDomainEvent;
