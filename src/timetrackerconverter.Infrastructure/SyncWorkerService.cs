namespace timetrackerconverter.Infrastructure;

using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using timetrackerconverter.Core.Interfaces;
using timetrackerconverter.Core.Services;

public class SyncWorkerService : BackgroundService
{
    private readonly Channel<Guid> _syncQueue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SyncWorkerService> _logger;
    private readonly IImportSessionStore _sessionStore;
    private readonly ISyncProgressStore _progressStore;
    private readonly ISyncResultStore _resultStore;

    public SyncWorkerService(
        IServiceScopeFactory scopeFactory,
        ILogger<SyncWorkerService> logger,
        IImportSessionStore sessionStore,
        ISyncProgressStore progressStore,
        ISyncResultStore resultStore)
    {
        _syncQueue = Channel.CreateUnbounded<Guid>();
        _scopeFactory = scopeFactory;
        _logger = logger;
        _sessionStore = sessionStore;
        _progressStore = progressStore;
        _resultStore = resultStore;
    }

    public async Task EnqueueSyncAsync(Guid importId)
    {
        await _syncQueue.Writer.WriteAsync(importId);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var importId in _syncQueue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessSyncAsync(importId, stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception during sync for import {ImportId}", importId);
            }
        }
    }

    private async Task ProcessSyncAsync(Guid importId, CancellationToken cancellationToken)
    {
        using (var scope = _scopeFactory.CreateScope())
        {
            var session = _sessionStore.GetSession(importId);
            if (session == null)
            {
                _logger.LogWarning("Import session {ImportId} not found", importId);
                return;
            }

            if (string.IsNullOrEmpty(session.UserId))
            {
                _logger.LogWarning("Import session {ImportId} has no user selected", importId);
                return;
            }

            try
            {
                using (var reader = new TraggoSqliteImportReader(session.FilePath))
                {
                    var client = scope.ServiceProvider.GetRequiredService<ITimeTaggerClient>();
                    var tagMappingStore = scope.ServiceProvider.GetRequiredService<ITagMappingStore>();
                    var syncService = scope.ServiceProvider.GetRequiredService<SyncService>();
                    var syncLogger = scope.ServiceProvider.GetRequiredService<SyncRunLogger>();

                    var progress = new Progress<SyncProgress>(p => _progressStore.UpdateProgress(importId, p));
                    var result = await syncService.SyncAsync(reader, session.UserId, progress, cancellationToken);

                    await syncLogger.LogSyncRunAsync(importId, result);
                    _logger.LogInformation("Sync completed for import {ImportId}: {Accepted} accepted, {Failed} failed",
                        importId, result.AcceptedRecords.Count, result.FailedRecords.Count);

                    _resultStore.StoreResult(importId, result);
                }

                // Cleanup - file is now safe to delete after reader is disposed
                await DeleteFileWithRetryAsync(session.FilePath);
                _sessionStore.DeleteSession(importId);
                _progressStore.DeleteProgress(importId);
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("Sync cancelled for import {ImportId}", importId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing sync for import {ImportId}", importId);
                throw;
            }
        }
    }

    private async Task DeleteFileWithRetryAsync(string filePath, int maxRetries = 5, int delayMs = 500)
    {
        for (int i = 0; i < maxRetries; i++)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                    return;
                }
            }
            catch (IOException ex)
            {
                if (i == maxRetries - 1)
                {
                    _logger.LogError(ex, "Failed to delete file {FilePath} after {MaxRetries} retries", filePath, maxRetries);
                    throw;
                }
                _logger.LogWarning("Attempt {Attempt} to delete file {FilePath} failed, retrying in {DelayMs}ms", i + 1, filePath, delayMs);
                await Task.Delay(delayMs);
            }
        }
    }
}
