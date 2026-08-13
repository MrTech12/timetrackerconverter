namespace timetrackerconverter.Core.Services;

public class SyncProgress
{
    public int TotalSpans { get; set; }
    public int BatchIndex { get; set; }
    public int BatchCount { get; set; }
    public int AcceptedSoFar { get; set; }
    public int FailedSoFar { get; set; }
}
