using System.Text.Json;
using Dapper;
using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

public sealed class RunLogRepository(IDbConnectionFactory dbFactory) : IRunLogRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = false,
        PropertyNameCaseInsensitive = true
    };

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

        // Large collections go to binary blobs; strip them from the JSON payload.
        byte[]? encountersBlob = null;
        byte[]? snapshotsBlob  = null;
        RunResult? slimResult  = result;

        if (result is not null)
        {
            if (result.Encounters is not null)
            {
                encountersBlob = EncounterSerializer.Serialize(result.Encounters);
                slimResult = slimResult! with { Encounters = null };
            }
            if (result.Snapshots.Count > 0)
            {
                snapshotsBlob = SnapshotSerializer.Serialize(result.Snapshots);
                slimResult = slimResult! with { Snapshots = [] };
            }
        }

        string? resultJson = slimResult is null ? null : JsonSerializer.Serialize(slimResult, JsonOptions);

        await conn.ExecuteAsync(
            """
            UPDATE RunLogs
            SET Status = @Status, FinishedAt = @FinishedAt, ResultJson = @ResultJson,
                EncountersBlob = @EncountersBlob, SnapshotsBlob = @SnapshotsBlob
            WHERE Id = @Id
            """,
            new
            {
                Status = status,
                FinishedAt = DateTime.UtcNow.ToString("O"),
                ResultJson = resultJson,
                EncountersBlob = encountersBlob,
                SnapshotsBlob  = snapshotsBlob,
                Id = runLogId
            });
    }

    public async Task<IReadOnlyList<RunLogEntry>> GetAllRecentAsync(int limit = 50)
    {
        await using var conn = dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<DbRow>(
            """
            SELECT Id, ConfigurationId, StartedAt, FinishedAt, LogFilePath, Status,
                   (EncountersBlob IS NOT NULL AND LENGTH(EncountersBlob) > 0) AS HasEncounters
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
        var rows = await conn.QueryAsync<DbRow>(
            """
            SELECT Id, ConfigurationId, StartedAt, FinishedAt, LogFilePath, Status,
                   (EncountersBlob IS NOT NULL AND LENGTH(EncountersBlob) > 0) AS HasEncounters
            FROM RunLogs
            WHERE ConfigurationId = @ConfigId
            ORDER BY StartedAt DESC
            """,
            new { ConfigId = configId });
        return rows.Select(MapRow).ToList();
    }

    public async Task<RunResult?> GetRunResultAsync(int runLogId)
    {
        await using var conn = dbFactory.CreateConnection();
        var row = await conn.QuerySingleOrDefaultAsync<ResultRow>(
            "SELECT ResultJson, EncountersBlob, SnapshotsBlob FROM RunLogs WHERE Id = @Id",
            new { Id = runLogId });

        if (row is null || row.ResultJson is null) return null;

        var result = JsonSerializer.Deserialize<RunResult>(row.ResultJson, JsonOptions);
        if (result is null) return null;

        // Prefer binary blobs; fall back to data already in JSON for legacy rows.
        if (row.EncountersBlob is { Length: > 0 })
            result = result with { Encounters = EncounterSerializer.Deserialize(row.EncountersBlob) };

        if (row.SnapshotsBlob is { Length: > 0 })
            result = result with { Snapshots = SnapshotSerializer.Deserialize(row.SnapshotsBlob) };

        return result;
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
        ResultJson = null,
        HasEncounters = r.HasEncounters != 0
    };

    private sealed record DbRow(
        long Id,
        long ConfigurationId,
        string StartedAt,
        string? FinishedAt,
        string LogFilePath,
        string Status,
        long HasEncounters);

    private sealed record ResultRow(string? ResultJson, byte[]? EncountersBlob, byte[]? SnapshotsBlob);
}
