namespace timetrackerconverter.Infrastructure;

using System.Collections.Concurrent;

public class InMemoryImportSessionStore : IImportSessionStore
{
    private readonly ConcurrentDictionary<Guid, ImportSession> _sessions = new();

    public ImportSession? GetSession(Guid importId)
    {
        _sessions.TryGetValue(importId, out var session);
        return session;
    }

    public ImportSession CreateSession(string filePath)
    {
        var session = new ImportSession(filePath, null, DateTime.UtcNow);
        return session;
    }

    public void UpdateSession(Guid importId, ImportSession session)
    {
        _sessions[importId] = session;
    }

    public void DeleteSession(Guid importId)
    {
        _sessions.TryRemove(importId, out _);
    }
}
