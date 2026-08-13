namespace timetrackerconverter.Test.Services;

using Xunit;
using Moq;
using timetrackerconverter.Core.Domain;
using timetrackerconverter.Core.Interfaces;
using timetrackerconverter.Core.Services;

public class SyncServiceTests
{
    [Fact]
    public async Task SyncAsync_ReturnsCorrectTotalCount()
    {
        var mockReader = new Mock<ITraggoImportReader>();
        var mockClient = new Mock<ITimeTaggerClient>();
        var mockStore = new Mock<ITagMappingStore>();

        var spans = new List<TraggoTimeSpan>
        {
            new("1", "user1", DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddHours(-1), "", new List<TraggoTag>()),
            new("2", "user1", DateTime.UtcNow.AddHours(-4), DateTime.UtcNow.AddHours(-3), "", new List<TraggoTag>()),
        };

        mockReader.Setup(r => r.GetTimeSpansAsync("user1")).ReturnsAsync(spans);
        mockStore.Setup(s => s.GetAllMappingsAsync()).ReturnsAsync(new List<TagMapping>());
        mockClient.Setup(c => c.PutRecordsAsync(It.IsAny<IEnumerable<TimeTaggerRecord>>()))
            .ReturnsAsync(new TimeTaggerResponse());

        var service = new SyncService(mockClient.Object, mockStore.Object);
        var result = await service.SyncAsync(mockReader.Object, "user1");

        Assert.Equal(2, result.TotalSpans);
    }

    [Fact]
    public async Task SyncAsync_CountsSkippedStillRunningSpans()
    {
        var mockReader = new Mock<ITraggoImportReader>();
        var mockClient = new Mock<ITimeTaggerClient>();
        var mockStore = new Mock<ITagMappingStore>();

        var spans = new List<TraggoTimeSpan>
        {
            new("1", "user1", DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddHours(-1), "", new List<TraggoTag>()),
            new("2", "user1", DateTime.UtcNow.AddHours(-1), null, "", new List<TraggoTag>()), // Still running
        };

        mockReader.Setup(r => r.GetTimeSpansAsync("user1")).ReturnsAsync(spans);
        mockStore.Setup(s => s.GetAllMappingsAsync()).ReturnsAsync(new List<TagMapping>());
        mockClient.Setup(c => c.PutRecordsAsync(It.IsAny<IEnumerable<TimeTaggerRecord>>()))
            .ReturnsAsync(new TimeTaggerResponse());

        var service = new SyncService(mockClient.Object, mockStore.Object);
        var result = await service.SyncAsync(mockReader.Object, "user1");

        Assert.Equal(1, result.SkippedStillRunning);
    }

    [Fact]
    public async Task SyncAsync_ReportsProgressAfterEachBatch()
    {
        var mockReader = new Mock<ITraggoImportReader>();
        var mockClient = new Mock<ITimeTaggerClient>();
        var mockStore = new Mock<ITagMappingStore>();

        var spans = Enumerable.Range(1, 50).Select(i =>
            new TraggoTimeSpan(i.ToString(), "user1", DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddHours(-1), "", new List<TraggoTag>())
        ).ToList();

        mockReader.Setup(r => r.GetTimeSpansAsync("user1")).ReturnsAsync(spans);
        mockStore.Setup(s => s.GetAllMappingsAsync()).ReturnsAsync(new List<TagMapping>());
        mockClient.Setup(c => c.PutRecordsAsync(It.IsAny<IEnumerable<TimeTaggerRecord>>()))
            .ReturnsAsync(new TimeTaggerResponse());

        var progressReports = new List<SyncProgress>();
        var progress = new Progress<SyncProgress>(p => progressReports.Add(p));

        var service = new SyncService(mockClient.Object, mockStore.Object);
        await service.SyncAsync(mockReader.Object, "user1", progress);

        // With 50 records and batch size 25, should have 2 progress reports
        Assert.Equal(2, progressReports.Count);
        Assert.Equal(1, progressReports[0].BatchIndex);
        Assert.Equal(2, progressReports[1].BatchIndex);
    }

    [Fact]
    public async Task SyncAsync_TrackAcceptedAndFailedRecords()
    {
        var mockReader = new Mock<ITraggoImportReader>();
        var mockClient = new Mock<ITimeTaggerClient>();
        var mockStore = new Mock<ITagMappingStore>();

        var spans = new List<TraggoTimeSpan>
        {
            new("1", "user1", DateTime.UtcNow.AddHours(-2), DateTime.UtcNow.AddHours(-1), "", new List<TraggoTag>()),
            new("2", "user1", DateTime.UtcNow.AddHours(-4), DateTime.UtcNow.AddHours(-3), "", new List<TraggoTag>()),
        };

        mockReader.Setup(r => r.GetTimeSpansAsync("user1")).ReturnsAsync(spans);
        mockStore.Setup(s => s.GetAllMappingsAsync()).ReturnsAsync(new List<TagMapping>());

        var response = new TimeTaggerResponse
        {
            Accepted = new Dictionary<string, bool> { { "traggo-1", true } },
            Failed = new Dictionary<string, bool> { { "traggo-2", true } },
            Errors = new Dictionary<string, string> { { "traggo-2", "Invalid record" } }
        };
        mockClient.Setup(c => c.PutRecordsAsync(It.IsAny<IEnumerable<TimeTaggerRecord>>()))
            .ReturnsAsync(response);

        var service = new SyncService(mockClient.Object, mockStore.Object);
        var result = await service.SyncAsync(mockReader.Object, "user1");

        Assert.Single(result.AcceptedRecords);
        Assert.Single(result.FailedRecords);
        Assert.Equal("Invalid record", result.ErrorMessages["2"]);
    }
}
