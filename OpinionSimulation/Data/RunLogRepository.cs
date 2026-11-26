using System.Text.Json;
using Dapper;
using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

public sealed class RunLogRepository(IDbConnectionFactory dbFactory) : IRunLogRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    public async Task<int> CreateAsync(int configId, string logFilePath)
    {
        await using var conn = dbFactory.CreateConnection();
        var id = await conn.ExecuteScalarAsync<long>(
            """
            INSERT INTO RunLogs (ConfigurationId, StartedAt, LogFilePath, Status)
            VALUES (@ConfigurationId, @StartedAt, @LogFilePath, 'running');
            SELECT last_insert_rowid();
            """,
            new
            {
                ConfigurationId = configId,
                StartedAt = DateTime.UtcNow.ToString("O"),
                LogFilePath = logFilePath
            });
        return (int)id;
    }

    public async Task UpdateStatusAsync(int runLogId, string status, RunResult? result = null)
    {
        await using var conn = dbFactory.CreateConnection();
        string? resultJson = result is null ? null : JsonSerializer.Serialize(result, JsonOptions);
        await conn.ExecuteAsync(
            """
            UPDATE RunLogs
            SET Status = @Status, FinishedAt = @FinishedAt, ResultJson = @ResultJson
            WHERE Id = @Id
            """,
            new
            {
                Status = status,
                FinishedAt = DateTime.UtcNow.ToString("O"),
                ResultJson = resultJson,
                Id = runLogId
            });
    }

    public async Task<IReadOnlyList<RunLogEntry>> GetAllRecentAsync(int limit = 50)
    {
        await using var conn = dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<DbRow>(
            """
            SELECT Id, ConfigurationId, StartedAt, FinishedAt, LogFilePath, Status
            FROM RunLogs
            ORDER BY StartedAt DESC
            LIMIT @Limit
            """,
            new { Limit = limit });
        return rows.Select(MapRow).ToList();
    }

    public async Task<IReadOnlyList<RunLogEntry>> GetByConfigAsync(int configId)
    {
        await using var conn = dbFactory.CreateConnection();
        // SQLite returns INTEGER as long and TEXT for dates — use a private DTO, then map.
        // ResultJson is excluded here — it can be megabytes per row.
        // Use GetResultJsonAsync(id) when you actually need to load a result.
        var rows = await conn.QueryAsync<DbRow>(
            """
            SELECT Id, ConfigurationId, StartedAt, FinishedAt, LogFilePath, Status
            FROM RunLogs
            WHERE ConfigurationId = @ConfigId
            ORDER BY StartedAt DESC
            """,
            new { ConfigId = configId });

        return rows.Select(MapRow).ToList();
    }

    public async Task<string?> GetResultJsonAsync(int runLogId)
    {
        await using var conn = dbFactory.CreateConnection();
        return await conn.ExecuteScalarAsync<string?>(
            "SELECT ResultJson FROM RunLogs WHERE Id = @Id",
            new { Id = runLogId });
    }

    public async Task DeleteByConfigAsync(int configId)
    {
        await using var conn = dbFactory.CreateConnection();
        await conn.ExecuteAsync(
            "DELETE FROM RunLogs WHERE ConfigurationId = @ConfigId",
            new { ConfigId = configId });
    }

    private static RunLogEntry MapRow(DbRow r) => new()
    {
        Id = (int)r.Id,
        ConfigurationId = (int)r.ConfigurationId,
        StartedAt = DateTime.Parse(r.StartedAt),
        FinishedAt = r.FinishedAt is null ? null : DateTime.Parse(r.FinishedAt),
        LogFilePath = r.LogFilePath,
        Status = r.Status,
        ResultJson = null
    };

    private sealed record DbRow(
        long Id,
        long ConfigurationId,
        string StartedAt,
        string? FinishedAt,
        string LogFilePath,
        string Status);
}
