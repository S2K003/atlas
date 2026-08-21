namespace Atlas.Modules.Incidents;

/// <summary>Registered singleton — see <see cref="ICommandCenterNotificationCounter"/>'s doc comment.</summary>
public sealed class CommandCenterNotificationCounter : ICommandCenterNotificationCounter
{
    private long _count;

    public long PublishedCount => Interlocked.Read(ref _count);

    public void Increment() => Interlocked.Increment(ref _count);
}
