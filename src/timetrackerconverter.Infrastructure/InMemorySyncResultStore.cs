namespace timetrackerconverter.Infrastructure;

using timetrackerconverter.Core.Services;

public class InMemorySyncResultStore : ISyncResultStore
{
    private readonly Dictionary<Guid, SyncResult> _results = new();

    public void StoreResult(Guid importId, SyncResult result)
    {
        _results[importId] = result;
    }

    public SyncResult? GetResult(Guid importId)
    {
        return _results.TryGetValue(importId, out var result) ? result : null;
    }

    public void DeleteResult(Guid importId)
    {
        _results.Remove(importId);
    }
}
