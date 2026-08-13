namespace timetrackerconverter.Infrastructure;

using Microsoft.Data.Sqlite;
using timetrackerconverter.Core.Domain;
using timetrackerconverter.Core.Interfaces;

public class TraggoSqliteImportReader : ITraggoImportReader
{
    private readonly SqliteConnection _connection;
    private bool _disposed = false;

    public TraggoSqliteImportReader(string filePath)
    {
        var connectionString = $"Data Source={filePath};Mode=ReadOnly";
        _connection = new SqliteConnection(connectionString);
    }

    public async Task<IReadOnlyList<TraggoUser>> GetUsersAsync()
    {
        await _connection.OpenAsync();
        await ValidateSchemaAsync();

        var users = new List<TraggoUser>();
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = "SELECT id, name FROM users";
            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var id = reader.GetString(0);
                    var name = reader.GetString(1);
                    users.Add(new TraggoUser(id, name));
                }
            }
        }

        return users;
    }

    public async Task<IReadOnlyList<TraggoTag>> GetDistinctTagsAsync(string userId)
    {
        await _connection.OpenAsync();
        var tags = new List<TraggoTag>();
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = @"
                SELECT DISTINCT tst.key, tst.string_value
                FROM time_span_tags tst
                JOIN time_spans ts ON ts.id = tst.time_span_id
                WHERE ts.user_id = @userId";
            command.Parameters.AddWithValue("@userId", userId);

            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var key = reader.GetString(0);
                    var value = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    tags.Add(new TraggoTag(key, value));
                }
            }
        }

        return tags;
    }

    public async Task<IReadOnlyList<TraggoTimeSpan>> GetTimeSpansAsync(string userId)
    {
        await _connection.OpenAsync();
        var timeSpans = new List<TraggoTimeSpan>();

        using (var command = _connection.CreateCommand())
        {
            command.CommandText = @"
                SELECT
                    ts.id, ts.user_id, ts.start_utc, ts.end_utc, ts.note
                FROM time_spans ts
                WHERE ts.user_id = @userId
                ORDER BY ts.start_utc";
            command.Parameters.AddWithValue("@userId", userId);

            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var id = reader.GetString(0);
                    var uid = reader.GetString(1);
                    var startUtc = reader.GetDateTime(2);
                    var endUtc = reader.IsDBNull(3) ? (DateTime?)null : reader.GetDateTime(3);
                    var note = reader.IsDBNull(4) ? "" : reader.GetString(4);

                    // Get tags for this time span
                    var tags = await GetTagsForTimeSpanAsync(id);

                    timeSpans.Add(new TraggoTimeSpan(id, uid, startUtc, endUtc, note, tags));
                }
            }
        }

        return timeSpans;
    }

    private async Task<IReadOnlyList<TraggoTag>> GetTagsForTimeSpanAsync(string timeSpanId)
    {
        if (_connection.State != System.Data.ConnectionState.Open)
            await _connection.OpenAsync();
        var tags = new List<TraggoTag>();
        using (var command = _connection.CreateCommand())
        {
            command.CommandText = @"
                SELECT key, string_value
                FROM time_span_tags
                WHERE time_span_id = @timeSpanId";
            command.Parameters.AddWithValue("@timeSpanId", timeSpanId);

            using (var reader = await command.ExecuteReaderAsync())
            {
                while (await reader.ReadAsync())
                {
                    var key = reader.GetString(0);
                    var value = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    tags.Add(new TraggoTag(key, value));
                }
            }
        }

        return tags;
    }

    private async Task ValidateSchemaAsync()
    {
        var requiredTables = new[] { "users", "time_spans", "time_span_tags" };

        foreach (var table in requiredTables)
        {
            using (var command = _connection.CreateCommand())
            {
                command.CommandText =
                    $"SELECT name FROM sqlite_master WHERE type='table' AND name=@tableName";
                command.Parameters.AddWithValue("@tableName", table);

                var result = await command.ExecuteScalarAsync();
                if (result == null)
                {
                    throw new InvalidOperationException(
                        $"Invalid Traggo export: table '{table}' not found");
                }
            }
        }
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            try
            {
                if (_connection != null)
                {
                    if (_connection.State == System.Data.ConnectionState.Open)
                    {
                        _connection.Close();
                    }
                    _connection.Dispose();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error closing connection: {ex}");
            }
            finally
            {
                _disposed = true;
            }
        }
    }
}
