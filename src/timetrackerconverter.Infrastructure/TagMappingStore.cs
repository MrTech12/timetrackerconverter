namespace timetrackerconverter.Infrastructure;

using Microsoft.Data.Sqlite;
using timetrackerconverter.Core.Domain;
using timetrackerconverter.Core.Interfaces;

public class TagMappingStore : ITagMappingStore
{
    private readonly string _dbPath;
    private readonly object _lock = new();

    public TagMappingStore(string appDataPath)
    {
        _dbPath = Path.Combine(appDataPath, "app.db");
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        lock (_lock)
        {
            var connectionString = $"Data Source={_dbPath}";
            using (var connection = new SqliteConnection(connectionString))
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
                        CREATE TABLE IF NOT EXISTS TagMappings (
                            TraggoKey TEXT NOT NULL,
                            TraggoValue TEXT NOT NULL,
                            Hashtag TEXT NOT NULL,
                            UNIQUE(TraggoKey, TraggoValue)
                        )";
                    command.ExecuteNonQuery();
                }
            }
        }
    }

    public async Task<TagMapping?> GetMappingAsync(string tagKey, string tagValue)
    {
        var connectionString = $"Data Source={_dbPath}";
        using (var connection = new SqliteConnection(connectionString))
        {
            await connection.OpenAsync();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = @"
                    SELECT TraggoKey, TraggoValue, Hashtag
                    FROM TagMappings
                    WHERE TraggoKey = @tagKey AND TraggoValue = @tagValue";
                command.Parameters.AddWithValue("@tagKey", tagKey);
                command.Parameters.AddWithValue("@tagValue", tagValue);

                using (var reader = await command.ExecuteReaderAsync())
                {
                    if (await reader.ReadAsync())
                    {
                        return new TagMapping(
                            reader.GetString(0),
                            reader.GetString(1),
                            reader.GetString(2));
                    }
                }
            }
        }

        return null;
    }

    public async Task<IReadOnlyList<TagMapping>> GetAllMappingsAsync()
    {
        var mappings = new List<TagMapping>();
        var connectionString = $"Data Source={_dbPath}";
        using (var connection = new SqliteConnection(connectionString))
        {
            await connection.OpenAsync();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "SELECT TraggoKey, TraggoValue, Hashtag FROM TagMappings";

                using (var reader = await command.ExecuteReaderAsync())
                {
                    while (await reader.ReadAsync())
                    {
                        mappings.Add(new TagMapping(
                            reader.GetString(0),
                            reader.GetString(1),
                            reader.GetString(2)));
                    }
                }
            }
        }

        return mappings;
    }

    public async Task SaveMappingAsync(TagMapping mapping)
    {
        await SaveMappingsAsync(new[] { mapping });
    }

    public async Task SaveMappingsAsync(IEnumerable<TagMapping> mappings)
    {
        var connectionString = $"Data Source={_dbPath}";
        using (var connection = new SqliteConnection(connectionString))
        {
            await connection.OpenAsync();
            using (var transaction = connection.BeginTransaction())
            {
                foreach (var mapping in mappings)
                {
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = @"
                            INSERT OR REPLACE INTO TagMappings (TraggoKey, TraggoValue, Hashtag)
                            VALUES (@tagKey, @tagValue, @hashtag)";
                        command.Parameters.AddWithValue("@tagKey", mapping.TraggoKey);
                        command.Parameters.AddWithValue("@tagValue", mapping.TraggoValue);
                        command.Parameters.AddWithValue("@hashtag", mapping.Hashtag);
                        await command.ExecuteNonQueryAsync();
                    }
                }

                transaction.Commit();
            }
        }
    }
}
