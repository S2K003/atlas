namespace Atlas.SharedKernel;

/// <summary>
/// A point on NOVA's map. Deliberately just latitude/longitude — NOVA is a
/// fictional, self-contained city (CLAUDE.md), so there's no real-world
/// geodesy requirement pulling this toward a full GIS value type.
/// </summary>
public readonly record struct GeoLocation
{
    public GeoLocation(double latitude, double longitude)
    {
        if (latitude is < -90 or > 90)
        {
            throw new ArgumentOutOfRangeException(nameof(latitude), latitude, "Latitude must be between -90 and 90.");
        }

        if (longitude is < -180 or > 180)
        {
            throw new ArgumentOutOfRangeException(nameof(longitude), longitude, "Longitude must be between -180 and 180.");
        }

        Latitude = latitude;
        Longitude = longitude;
    }

    public double Latitude { get; }

    public double Longitude { get; }
}
