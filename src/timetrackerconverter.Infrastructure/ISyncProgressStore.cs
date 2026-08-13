namespace timetrackerconverter.Infrastructure;

using timetrackerconverter.Core.Services;

public interface ISyncProgressStore
{
    void UpdateProgress(Guid importId, SyncProgress progress);
    SyncProgress? GetProgress(Guid importId);
    void DeleteProgress(Guid importId);
}
