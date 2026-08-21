namespace Atlas.SharedKernel;

/// <summary>
/// Thrown when code attempts an <see cref="EntityState"/> transition
/// <see cref="EntityStateTransitions"/> rejects. Deliberately not silently
/// clamped or ignored — docs/ARCHITECTURE.md §5.
/// </summary>
public sealed class InvalidEntityStateTransitionException : Exception
{
    public InvalidEntityStateTransitionException(EntityState from, EntityState to)
        : base($"Cannot transition entity state from {from} to {to}.")
    {
        From = from;
        To = to;
    }

    public EntityState From { get; }

    public EntityState To { get; }
}
