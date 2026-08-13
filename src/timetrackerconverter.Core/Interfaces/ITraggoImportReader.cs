namespace timetrackerconverter.Core.Interfaces;

using Domain;

public interface ITraggoImportReader : IDisposable
{
    Task<IReadOnlyList<TraggoUser>> GetUsersAsync();
    Task<IReadOnlyList<TraggoTag>> GetDistinctTagsAsync(string userId);
    Task<IReadOnlyList<TraggoTimeSpan>> GetTimeSpansAsync(string userId);
}
