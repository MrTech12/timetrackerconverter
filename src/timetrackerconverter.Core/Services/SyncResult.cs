namespace timetrackerconverter.Core.Services;

public class SyncResult
{
    public int TotalSpans { get; set; }
    public int SkippedStillRunning { get; set; }
    public Dictionary<string, bool> AcceptedRecords { get; set; } = new();
    public Dictionary<string, bool> FailedRecords { get; set; } = new();
    public Dictionary<string, string> ErrorMessages { get; set; } = new();
}
