namespace timetrackerconverter.Test.Services;

using Xunit;
using timetrackerconverter.Core.Domain;
using timetrackerconverter.Core.Services;

public class RecordMapperTests
{
    [Fact]
    public void Map_ExcludesStillRunningSpans()
    {
        var span = new TraggoTimeSpan("1", "user1", DateTime.UtcNow.AddHours(-1), null, "note", new List<TraggoTag>());
        var mappings = new Dictionary<(string, string), string>();

        var result = RecordMapper.Map(span, mappings);

        Assert.Null(result);
    }

    [Fact]
    public void Map_IncludesCompletedSpans()
    {
        var start = DateTime.UtcNow.AddHours(-2);
        var end = DateTime.UtcNow.AddHours(-1);
        var span = new TraggoTimeSpan("1", "user1", start, end, "test note", new List<TraggoTag>());
        var mappings = new Dictionary<(string, string), string>();

        var result = RecordMapper.Map(span, mappings);

        Assert.NotNull(result);
        Assert.StartsWith("traggo-", result.Key);
    }

    [Fact]
    public void Map_MapsKnownTags()
    {
        var start = DateTime.UtcNow.AddHours(-2);
        var end = DateTime.UtcNow.AddHours(-1);
        var tags = new List<TraggoTag> { new("project", "myapp") };
        var span = new TraggoTimeSpan("1", "user1", start, end, "", tags);
        var mappings = new Dictionary<(string, string), string> { { ("project", "myapp"), "#coding" } };

        var result = RecordMapper.Map(span, mappings);

        Assert.NotNull(result);
        Assert.Contains("#coding", result.Ds);
    }

    [Fact]
    public void Map_UsesDefaultForUnmappedTags()
    {
        var start = DateTime.UtcNow.AddHours(-2);
        var end = DateTime.UtcNow.AddHours(-1);
        var tags = new List<TraggoTag> { new("project", "unknown") };
        var span = new TraggoTimeSpan("1", "user1", start, end, "", tags);
        var mappings = new Dictionary<(string, string), string>();

        var result = RecordMapper.Map(span, mappings);

        Assert.NotNull(result);
        Assert.Contains("#project_unknown", result.Ds);
    }

    [Fact]
    public void Map_IncludesNoteAsTrailingText()
    {
        var start = DateTime.UtcNow.AddHours(-2);
        var end = DateTime.UtcNow.AddHours(-1);
        var span = new TraggoTimeSpan("1", "user1", start, end, "detailed note", new List<TraggoTag>());
        var mappings = new Dictionary<(string, string), string>();

        var result = RecordMapper.Map(span, mappings);

        Assert.NotNull(result);
        Assert.Contains("detailed note", result.Ds);
    }

    [Fact]
    public void Map_HandlesNoteWithHashtagsAsIntendedTagTokens()
    {
        var start = DateTime.UtcNow.AddHours(-2);
        var end = DateTime.UtcNow.AddHours(-1);
        var span = new TraggoTimeSpan("1", "user1", start, end, "fixes #123", new List<TraggoTag>());
        var mappings = new Dictionary<(string, string), string>();

        var result = RecordMapper.Map(span, mappings);

        Assert.NotNull(result);
        Assert.Contains("#123", result.Ds); // #word in note is treated as a tag token by TimeTagger, intentional
    }

    [Fact]
    public void Map_GeneratesDeterministicKeyFromSpanId()
    {
        var start = DateTime.UtcNow.AddHours(-2);
        var end = DateTime.UtcNow.AddHours(-1);
        var span = new TraggoTimeSpan("abc123", "user1", start, end, "", new List<TraggoTag>());
        var mappings = new Dictionary<(string, string), string>();

        var result1 = RecordMapper.Map(span, mappings);
        var result2 = RecordMapper.Map(span, mappings);

        Assert.NotNull(result1);
        Assert.NotNull(result2);
        Assert.Equal(result1.Key, result2.Key);
        Assert.Equal("traggo-abc123", result1.Key);
    }
}
