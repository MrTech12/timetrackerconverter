namespace timetrackerconverter.Core.Interfaces;

using Domain;

public interface ITagMappingStore
{
    Task<TagMapping?> GetMappingAsync(string tagKey, string tagValue);
    Task<IReadOnlyList<TagMapping>> GetAllMappingsAsync();
    Task SaveMappingAsync(TagMapping mapping);
    Task SaveMappingsAsync(IEnumerable<TagMapping> mappings);
}
