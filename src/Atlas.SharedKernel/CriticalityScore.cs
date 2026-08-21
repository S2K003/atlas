namespace Atlas.SharedKernel;

/// <summary>
/// A 0-1 criticality score (docs/DOMAIN_SPEC.md "Criticality") affecting
/// prioritization, incident severity, intervention planning, and AI
/// recommendations. A value type so "criticality" can never silently be an
/// out-of-range double passed around by convention.
/// </summary>
public readonly record struct CriticalityScore
{
    public CriticalityScore(double value)
    {
        if (value is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "Criticality score must be between 0 and 1.");
        }

        Value = value;
    }

    public double Value { get; }

    public static implicit operator double(CriticalityScore score) => score.Value;
}
