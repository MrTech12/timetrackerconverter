namespace timetrackerconverter.Infrastructure;

using System.Collections.Concurrent;
using timetrackerconverter.Core.Services;

public class InMemorySyncProgressStore : ISyncProgressStore
{
    private readonly ConcurrentDictionary<Guid, SyncProgress> _progress = new();

    public void UpdateProgress(Guid importId, SyncProgress progress)
    {
        _progress[importId] = progress;
    }

    public SyncProgress? GetProgress(Guid importId)
    {
        _progress.TryGetValue(importId, out var progress);
        return progress;
    }

    public void DeleteProgress(Guid importId)
    {
        _progress.TryRemove(importId, out _);
    }
}
