namespace timetrackerconverter.Infrastructure;

public interface IImportSessionStore
{
    ImportSession? GetSession(Guid importId);
    ImportSession CreateSession(string filePath);
    void UpdateSession(Guid importId, ImportSession session);
    void DeleteSession(Guid importId);
}
