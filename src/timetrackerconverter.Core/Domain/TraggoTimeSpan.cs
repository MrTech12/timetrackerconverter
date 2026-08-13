namespace timetrackerconverter.Core.Domain;

public class TraggoTimeSpan
{
    public string Id { get; set; }
    public string UserId { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime? EndUtc { get; set; }
    public string Note { get; set; }
    public IReadOnlyList<TraggoTag> Tags { get; set; }

    public TraggoTimeSpan(string id, string userId, DateTime startUtc, DateTime? endUtc, string note, IReadOnlyList<TraggoTag> tags)
    {
        Id = id;
        UserId = userId;
        StartUtc = startUtc;
        EndUtc = endUtc;
        Note = note;
        Tags = tags;
    }
}
