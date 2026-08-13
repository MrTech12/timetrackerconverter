namespace timetrackerconverter.Core.Services;

using Domain;
using Interfaces;

public class SyncService
{
    private readonly ITraggoImportReader _importReader;
    private readonly ITimeTaggerClient _timerTagggerClient;
    private readonly ITagMappingStore _tagMappingStore;
    private const int BatchSize = 25;

    public SyncService(
        ITraggoImportReader importReader,
        ITimeTaggerClient timerTagggerClient,
        ITagMappingStore tagMappingStore)
    {
        _importReader = importReader;
        _timerTagggerClient = timerTagggerClient;
        _tagMappingStore = tagMappingStore;
    }

    public async Task<SyncResult> SyncAsync(
        string userId,
        IProgress<SyncProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var result = new SyncResult();

        // Get all time spans for the user
        var timeSpans = await _importReader.GetTimeSpansAsync(userId);
        result.TotalSpans = timeSpans.Count;

        // Get tag mappings
        var mappings = await _tagMappingStore.GetAllMappingsAsync();
        var mappingDict = mappings.ToDictionary(m => (m.TraggoKey, m.TraggoValue), m => m.Hashtag);

        // Map Traggo spans to TimeTagger records
        var recordsWithIds = new List<(string TraggoId, TimeTaggerRecord Record)>();
        foreach (var span in timeSpans)
        {
            var record = RecordMapper.Map(span, mappingDict);
            if (record == null)
            {
                result.SkippedStillRunning++;
            }
            else
            {
                recordsWithIds.Add((span.Id, record));
            }
        }

        // Send records in batches
        var syncableRecords = recordsWithIds.ToList();
        var batchCount = (syncableRecords.Count + BatchSize - 1) / BatchSize;

        for (int i = 0; i < syncableRecords.Count; i += BatchSize)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var batch = syncableRecords.Skip(i).Take(BatchSize).ToList();
            var records = batch.Select(x => x.Record).ToList();
            var response = await _timerTagggerClient.PutRecordsAsync(records);

            // Track results keyed by Traggo time span id
            for (int j = 0; j < batch.Count; j++)
            {
                var (traggoId, record) = batch[j];
                if (response.Accepted.ContainsKey(record.Key))
                {
                    result.AcceptedRecords[traggoId] = true;
                }
                else if (response.Failed.ContainsKey(record.Key))
                {
                    result.FailedRecords[traggoId] = true;
                    if (response.Errors.TryGetValue(record.Key, out var error))
                    {
                        result.ErrorMessages[traggoId] = error;
                    }
                }
            }

            // Report progress after each batch
            var batchIndex = (i / BatchSize) + 1;
            progress?.Report(new SyncProgress
            {
                TotalSpans = result.TotalSpans,
                BatchIndex = batchIndex,
                BatchCount = batchCount,
                AcceptedSoFar = result.AcceptedRecords.Count,
                FailedSoFar = result.FailedRecords.Count
            });
        }

        return result;
    }
}
