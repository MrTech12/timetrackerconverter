namespace timetrackerconverter.Infrastructure;

public class ImportSession
{
    public string FilePath { get; set; }
    public string? UserId { get; set; }
    public DateTime ImportedAtUtc { get; set; }

    public ImportSession(string filePath, string? userId, DateTime importedAtUtc)
    {
        FilePath = filePath;
        UserId = userId;
        ImportedAtUtc = importedAtUtc;
    }
}
