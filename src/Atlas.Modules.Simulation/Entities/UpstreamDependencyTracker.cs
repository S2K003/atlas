using Atlas.SharedKernel;

namespace Atlas.Modules.Simulation.Entities;

/// <summary>
/// Tracks which of an entity's upstream dependencies are currently down,
/// for an entity that depends on more than one thing (or just one, the
/// common case so far). The entity is considered fed/served exactly when
/// <see cref="IsSatisfied"/> — down as soon as *any* tracked dependency
/// fails, back up only once *all* of them have recovered.
///
/// Extracted once <c>Hospital</c> needed a second real dependency
/// (<c>CommsHub</c>, alongside <c>PowerGrid</c>) — the single
/// <c>_hasPower</c> bool every entity used before this can't distinguish
/// "recovered from every failure" from "recovered from just one of
/// several", so reusing it verbatim for a two-dependency entity would be
/// a real bug, not a style choice. <c>PowerGrid</c>/<c>TrafficSignal</c>
/// (genuinely single-dependency today) also use this now, so there's one
/// tested implementation of "how a dependent reacts to its upstream"
/// instead of the same few lines duplicated per entity type.
///
/// Deliberately immutable (<see cref="Record"/> returns a new instance
/// rather than mutating this one) rather than wrapping a mutable
/// <see cref="HashSet{T}"/> in place — <see cref="SimulatedEntity.Clone"/>'s
/// own doc comment is explicit that <c>MemberwiseClone</c> is only
/// correct here because every field is immutable or a value type; a
/// mutable field would need a bespoke deep-copying <c>Clone</c> override
/// on every entity that has one. Immutable-by-replacement sidesteps that
/// entirely: the clone and the original each hold their own field
/// pointing at the *same* tracker instance right after
/// <c>MemberwiseClone</c>, which is safe forever after because neither
/// one will ever mutate that instance — each future <see cref="Record"/>
/// call produces a new instance and only reassigns its own entity's
/// field.
/// </summary>
public sealed class UpstreamDependencyTracker
{
    public static readonly UpstreamDependencyTracker Empty = new(new HashSet<Guid>());

    private readonly IReadOnlySet<Guid> _down;

    private UpstreamDependencyTracker(IReadOnlySet<Guid> down)
    {
        _down = down;
    }

    /// <summary>True when no tracked dependency is currently down.</summary>
    public bool IsSatisfied => _down.Count == 0;

    /// <summary>
    /// Records one upstream dependency's new state and returns the
    /// resulting tracker. <paramref name="satisfactionChanged"/> is true
    /// only when this call flipped <see cref="IsSatisfied"/>'s overall
    /// value — the caller only needs to actually react (transition state,
    /// emit events) when that's true; a second dependency failing while
    /// the entity is already down, or one of several recovering while
    /// another is still down, correctly produces no observable reaction.
    /// </summary>
    public UpstreamDependencyTracker Record(Guid upstreamEntityId, EntityState upstreamNewState, out bool satisfactionChanged)
    {
        var wasSatisfied = IsSatisfied;

        HashSet<Guid> next = [.. _down];
        if (upstreamNewState is EntityState.Critical or EntityState.Offline)
        {
            next.Add(upstreamEntityId);
        }
        else if (upstreamNewState == EntityState.Healthy)
        {
            next.Remove(upstreamEntityId);
        }

        var result = new UpstreamDependencyTracker(next);
        satisfactionChanged = wasSatisfied != result.IsSatisfied;
        return result;
    }
}
