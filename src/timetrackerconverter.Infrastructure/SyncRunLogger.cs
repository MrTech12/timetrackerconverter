namespace timetrackerconverter.Infrastructure;

using timetrackerconverter.Core.Services;

public class SyncRunLogger
{
    private readonly string _logsPath;

    public SyncRunLogger(string appDataPath)
    {
        _logsPath = Path.Combine(appDataPath, "logs");
        Directory.CreateDirectory(_logsPath);
    }

    public async Task LogSyncRunAsync(Guid importId, SyncResult result)
    {
        var timestamp = DateTime.UtcNow.ToString("yyyy-MM-dd_HH-mm-ss");
        var logFileName = $"sync-{importId}-{timestamp}.log";
        var logPath = Path.Combine(_logsPath, logFileName);

        var lines = new List<string>
        {
            $"Sync Run: {importId}",
            $"Timestamp: {DateTime.UtcNow:O}",
            $"Total Spans: {result.TotalSpans}",
            $"Skipped (still running): {result.SkippedStillRunning}",
            $"Accepted: {result.AcceptedRecords.Count}",
            $"Failed: {result.FailedRecords.Count}",
            ""
        };

        if (result.ErrorMessages.Count > 0)
        {
            lines.Add("Errors:");
            foreach (var (traggoId, error) in result.ErrorMessages)
            {
                lines.Add($"  - Traggo ID {traggoId}: {error}");
            }
            lines.Add("");
        }

        await File.WriteAllLinesAsync(logPath, lines);
    }

    public string GetLogPath(Guid importId)
    {
        var files = Directory.GetFiles(_logsPath, $"sync-{importId}-*.log")
            .OrderByDescending(f => f)
            .FirstOrDefault();
        return files ?? "";
    }
}
