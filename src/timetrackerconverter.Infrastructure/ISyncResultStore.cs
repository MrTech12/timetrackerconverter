namespace timetrackerconverter.Infrastructure;

using timetrackerconverter.Core.Services;

public interface ISyncResultStore
{
    void StoreResult(Guid importId, SyncResult result);
    SyncResult? GetResult(Guid importId);
    void DeleteResult(Guid importId);
}
