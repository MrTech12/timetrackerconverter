namespace timetrackerconverter.MVC.Controllers;

using Microsoft.AspNetCore.Mvc;
using timetrackerconverter.Core.Interfaces;
using timetrackerconverter.Core.Services;
using timetrackerconverter.Infrastructure;

public class ImportController : Controller
{
    private readonly IImportSessionStore _sessionStore;
    private readonly ISyncProgressStore _progressStore;
    private readonly ITagMappingStore _tagMappingStore;
    private readonly SyncWorkerService _syncWorker;
    private readonly ISyncResultStore _resultStore;

    public ImportController(
        IImportSessionStore sessionStore,
        ISyncProgressStore progressStore,
        ITagMappingStore tagMappingStore,
        SyncWorkerService syncWorker,
        ISyncResultStore resultStore)
    {
        _sessionStore = sessionStore;
        _progressStore = progressStore;
        _tagMappingStore = tagMappingStore;
        _syncWorker = syncWorker;
        _resultStore = resultStore;
    }

    // Step 1: Upload
    public IActionResult Index()
    {
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Index(IFormFile file)
    {
        if (file == null || file.Length == 0)
        {
            ModelState.AddModelError("file", "Please select a file");
            return View();
        }

        if (!file.FileName.EndsWith(".db", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("file", "Please upload a .db file");
            return View();
        }

        var appDataPath = Path.Combine(AppContext.BaseDirectory, "App_Data");
        var importsPath = Path.Combine(appDataPath, "imports");
        Directory.CreateDirectory(importsPath);

        var importId = Guid.NewGuid();
        var filePath = Path.Combine(importsPath, $"{importId}.db");

        using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        var session = _sessionStore.CreateSession(filePath);
        _sessionStore.UpdateSession(importId, session);

        return RedirectToAction("SelectUser", new { importId });
    }

    // Step 2: Select User
    public async Task<IActionResult> SelectUser(Guid importId)
    {
        var session = _sessionStore.GetSession(importId);
        if (session == null)
            return NotFound();

        using (var reader = new TraggoSqliteImportReader(session.FilePath))
        {
            var users = await reader.GetUsersAsync();
            var model = new SelectUserModel { ImportId = importId, Users = users };
            return View(model);
        }
    }

    [HttpPost]
    public async Task<IActionResult> SelectUser(Guid importId, string userId)
    {
        var session = _sessionStore.GetSession(importId);
        if (session == null)
            return NotFound();

        session.UserId = userId;
        _sessionStore.UpdateSession(importId, session);

        return RedirectToAction("MapTags", new { importId });
    }

    // Step 3: Map Tags
    public async Task<IActionResult> MapTags(Guid importId)
    {
        var session = _sessionStore.GetSession(importId);
        if (session == null || string.IsNullOrEmpty(session.UserId))
            return NotFound();

        using (var reader = new TraggoSqliteImportReader(session.FilePath))
        {
            var tags = await reader.GetDistinctTagsAsync(session.UserId);
            var existingMappings = await _tagMappingStore.GetAllMappingsAsync();
            var mappingDict = existingMappings.ToDictionary(m => (m.TraggoKey, m.TraggoValue));

            var tagMappings = tags.Select(t =>
            {
                var key = (t.Key, t.Value);
                var hashtag = mappingDict.ContainsKey(key)
                    ? mappingDict[key].Hashtag
                    : $"#{t.Key}" + (string.IsNullOrEmpty(t.Value) ? "" : $"_{t.Value}");
                return new TagMappingModel { Key = t.Key, Value = t.Value, Hashtag = hashtag };
            }).ToList();

            var model = new MapTagsModel { ImportId = importId, TagMappings = tagMappings };
            return View(model);
        }
    }

    [HttpPost]
    public async Task<IActionResult> MapTags(Guid importId, [FromForm] string[] keys, [FromForm] string[] values, [FromForm] string[] hashtags)
    {
        var session = _sessionStore.GetSession(importId);
        if (session == null)
            return NotFound();

        var mappings = new List<timetrackerconverter.Core.Domain.TagMapping>();
        for (int i = 0; i < keys.Length; i++)
        {
            mappings.Add(new timetrackerconverter.Core.Domain.TagMapping(keys[i], values[i], hashtags[i]));
        }

        await _tagMappingStore.SaveMappingsAsync(mappings);

        return RedirectToAction("Preview", new { importId });
    }

    // Step 4: Preview
    public async Task<IActionResult> Preview(Guid importId)
    {
        var session = _sessionStore.GetSession(importId);
        if (session == null || string.IsNullOrEmpty(session.UserId))
            return NotFound();

        using (var reader = new TraggoSqliteImportReader(session.FilePath))
        {
            var timeSpans = await reader.GetTimeSpansAsync(session.UserId);
            var mappings = await _tagMappingStore.GetAllMappingsAsync();
            var mappingDict = mappings.ToDictionary(m => (m.TraggoKey, m.TraggoValue), m => m.Hashtag);

            var records = new List<(string TraggoId, timetrackerconverter.Core.Domain.TimeTaggerRecord? Record)>();
            foreach (var span in timeSpans)
            {
                var record = RecordMapper.Map(span, mappingDict);
                records.Add((span.Id, record));
            }

            var model = new PreviewModel
            {
                ImportId = importId,
                TotalSpans = timeSpans.Count,
                SkippedStillRunning = records.Count(r => r.Record == null),
                Records = records.Where(r => r.Record != null).Select(r => new RecordPreviewModel
                {
                    TraggoId = r.TraggoId,
                    Key = r.Record!.Key,
                    Ds = r.Record!.Ds
                }).ToList()
            };

            return View(model);
        }
    }

    // Step 5: Sync
    [HttpPost]
    public async Task<IActionResult> Sync(Guid importId)
    {
        var session = _sessionStore.GetSession(importId);
        if (session == null)
            return NotFound();

        await _syncWorker.EnqueueSyncAsync(importId);

        return RedirectToAction("SyncStatus", new { importId });
    }

    // Step 6: Sync Status
    public IActionResult SyncStatus(Guid importId)
    {
        var progress = _progressStore.GetProgress(importId);
        var result = _resultStore.GetResult(importId);
        var isComplete = result != null;

        if (isComplete)
            return RedirectToAction("SyncResult", new { importId });

        var model = new SyncStatusModel { ImportId = importId, Progress = progress, IsComplete = isComplete };
        return View(model);
    }

    // Step 7: Sync Result
    public IActionResult SyncResult(Guid importId)
    {
        var result = _resultStore.GetResult(importId);
        if (result == null)
            return NotFound();

        var model = new SyncResultModel { ImportId = importId, Result = result };
        return View(model);
    }
}

public class SelectUserModel
{
    public Guid ImportId { get; set; }
    public IReadOnlyList<timetrackerconverter.Core.Domain.TraggoUser> Users { get; set; } = new List<timetrackerconverter.Core.Domain.TraggoUser>();
}

public class MapTagsModel
{
    public Guid ImportId { get; set; }
    public List<TagMappingModel> TagMappings { get; set; } = new();
}

public class TagMappingModel
{
    public required string Key { get; set; }
    public required string Value { get; set; }
    public required string Hashtag { get; set; }
}

public class PreviewModel
{
    public Guid ImportId { get; set; }
    public int TotalSpans { get; set; }
    public int SkippedStillRunning { get; set; }
    public List<RecordPreviewModel> Records { get; set; } = new();
}

public class RecordPreviewModel
{
    public required string TraggoId { get; set; }
    public required string Key { get; set; }
    public required string Ds { get; set; }
}

public class SyncStatusModel
{
    public Guid ImportId { get; set; }
    public timetrackerconverter.Core.Services.SyncProgress? Progress { get; set; }
    public bool IsComplete { get; set; }
}

public class SyncResultModel
{
    public Guid ImportId { get; set; }
    public timetrackerconverter.Core.Services.SyncResult Result { get; set; } = new();
}
