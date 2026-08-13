namespace timetrackerconverter.Core.Services;

using Domain;

public static class RecordMapper
{
    private const string KeyPrefix = "traggo-";

    public static TimeTaggerRecord? Map(
        TraggoTimeSpan timeSpan,
        IReadOnlyDictionary<(string, string), string> tagMappings)
    {
        // Exclude still-running spans (no EndUtc)
        if (timeSpan.EndUtc == null)
            return null;

        var key = GenerateKey(timeSpan.Id);
        var t1 = ToUnixSeconds(timeSpan.StartUtc);
        var t2 = ToUnixSeconds(timeSpan.EndUtc.Value);
        var mt = ToUnixSeconds(DateTime.UtcNow);
        const double st = 0.0;

        var mappedTags = MapTags(timeSpan.Tags, tagMappings);
        var ds = BuildDescription(mappedTags, timeSpan.Note);

        return new TimeTaggerRecord(key, t1, t2, ds, mt, st);
    }

    private static string GenerateKey(string timeSpanId)
    {
        return $"{KeyPrefix}{timeSpanId}";
    }

    private static long ToUnixSeconds(DateTime dateTime)
    {
        return new DateTimeOffset(dateTime).ToUnixTimeSeconds();
    }

    private static List<string> MapTags(
        IReadOnlyList<TraggoTag> tags,
        IReadOnlyDictionary<(string, string), string> tagMappings)
    {
        var mapped = new HashSet<string>();

        foreach (var tag in tags)
        {
            var key = (tag.Key, tag.Value);
            if (tagMappings.TryGetValue(key, out var hashtag))
            {
                mapped.Add(hashtag);
            }
            else
            {
                // Fallback to default format if no mapping exists
                var defaultTag = string.IsNullOrEmpty(tag.Value)
                    ? $"#{tag.Key}"
                    : $"#{tag.Key}_{tag.Value}";
                mapped.Add(defaultTag);
            }
        }

        return mapped.ToList();
    }

    private static string BuildDescription(List<string> mappedTags, string note)
    {
        var description = string.Join(" ", mappedTags);
        if (!string.IsNullOrEmpty(note))
        {
            if (!string.IsNullOrEmpty(description))
                description += " ";
            description += note;
        }
        return description;
    }
}
