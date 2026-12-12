namespace IWebClassroom.Server.Services;

public sealed class CloudNodeStatusStore
{
    private readonly object _gate = new();
    private CloudNodeConnectivitySnapshot _snapshot = new(false, null, null);

    public CloudNodeConnectivitySnapshot Snapshot()
    {
        lock (_gate)
        {
            return _snapshot;
        }
    }

    public void MarkContact()
    {
        lock (_gate)
        {
            _snapshot = new(true, DateTimeOffset.UtcNow, null);
        }
    }

    public void MarkFailure(string error)
    {
        lock (_gate)
        {
            _snapshot = _snapshot with
            {
                Reachable = false,
                Error = string.IsNullOrWhiteSpace(error) ? "central_management_unavailable" : error
            };
        }
    }
}

public sealed record CloudNodeConnectivitySnapshot(
    bool Reachable,
    DateTimeOffset? LastContactUtc,
    string? Error);
