namespace timetrackerconverter.Core.Interfaces;

using Domain;

public interface ITimeTaggerClient
{
    Task<string> GetVersionAsync();
    Task<TimeTaggerResponse> PutRecordsAsync(IEnumerable<TimeTaggerRecord> records);
}

public class TimeTaggerResponse
{
    public Dictionary<string, bool> Accepted { get; set; } = new();
    public Dictionary<string, bool> Failed { get; set; } = new();
    public Dictionary<string, string> Errors { get; set; } = new();
}
