using System.Text.Json;
using Dapper;
using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

public sealed class ExperimentRepository(IDbConnectionFactory dbFactory) : IExperimentRepository
{
    private static readonly JsonSerializerOptions JsonOpts =
        new() { WriteIndented = false, PropertyNameCaseInsensitive = true };

    public async Task<IReadOnlyList<ExperimentDefinition>> GetAllAsync()
    {
        await using var conn = dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<DbRow>(
            "SELECT Id, Name, Purpose, CreatedAt, DefinitionJson FROM Experiments ORDER BY CreatedAt DESC");
        return rows.Select(r => Deserialize(r.Id, r.DefinitionJson)).ToList();
    }

    public async Task<ExperimentDefinition?> GetByIdAsync(int id)
    {
        await using var conn = dbFactory.CreateConnection();
        var row = await conn.QueryFirstOrDefaultAsync<DbRow>(
            "SELECT Id, Name, Purpose, CreatedAt, DefinitionJson FROM Experiments WHERE Id = @Id",
            new { Id = id });
        return row is null ? null : Deserialize(row.Id, row.DefinitionJson);
    }

    public async Task<int> SaveAsync(ExperimentDefinition experiment)
    {
        await using var conn = dbFactory.CreateConnection();
        string json = JsonSerializer.Serialize(experiment, JsonOpts);

        if (experiment.Id == 0)
        {
            experiment.CreatedAt = DateTime.UtcNow;
            var id = await conn.ExecuteScalarAsync<long>(
                """
                INSERT INTO Experiments (Name, Purpose, RepeatCount, SeedStrategy, BaseSeed, CreatedAt, DefinitionJson)
                VALUES (@Name, @Purpose, @RepeatCount, @SeedStrategy, @BaseSeed, @CreatedAt, @DefinitionJson);
                SELECT last_insert_rowid();
                """,
                new
                {
                    experiment.Name,
                    Purpose       = experiment.Purpose.ToString(),
                    experiment.RepeatCount,
                    SeedStrategy  = experiment.SeedStrategy.ToString(),
                    experiment.BaseSeed,
                    CreatedAt     = experiment.CreatedAt.ToString("O"),
                    DefinitionJson = json
                });
            experiment.Id = (int)id;
        }
        else
        {
            await conn.ExecuteAsync(
                """
                UPDATE Experiments
                SET Name = @Name, Purpose = @Purpose, RepeatCount = @RepeatCount,
                    SeedStrategy = @SeedStrategy, BaseSeed = @BaseSeed, DefinitionJson = @DefinitionJson
                WHERE Id = @Id
                """,
                new
                {
                    experiment.Name,
                    Purpose        = experiment.Purpose.ToString(),
                    experiment.RepeatCount,
                    SeedStrategy   = experiment.SeedStrategy.ToString(),
                    experiment.BaseSeed,
                    DefinitionJson = json,
                    experiment.Id
                });
        }

        return experiment.Id;
    }

    public async Task DeleteAsync(int id)
    {
        await using var conn = dbFactory.CreateConnection();
        await conn.ExecuteAsync("DELETE FROM ExperimentRuns WHERE ExperimentId = @Id", new { Id = id });
        await conn.ExecuteAsync("DELETE FROM Experiments WHERE Id = @Id", new { Id = id });
    }

    public async Task<int> SaveRunResultAsync(int experimentId, ExperimentResult result)
    {
        await using var conn = dbFactory.CreateConnection();
        string json = JsonSerializer.Serialize(result, JsonOpts);
        var id = await conn.ExecuteScalarAsync<long>(
            """
            INSERT INTO ExperimentRuns (ExperimentId, StartedAt, FinishedAt, Status, ResultJson)
            VALUES (@ExperimentId, @StartedAt, @FinishedAt, @Status, @ResultJson);
            SELECT last_insert_rowid();
            """,
            new
            {
                ExperimentId = experimentId,
                StartedAt    = result.StartedAt.ToString("O"),
                FinishedAt   = result.FinishedAt.ToString("O"),
                Status       = result.AssertionsPassed ? "passed" : "completed",
                ResultJson   = json
            });
        return (int)id;
    }

    public async Task<ExperimentResult?> GetLatestRunResultAsync(int experimentId)
    {
        await using var conn = dbFactory.CreateConnection();
        var json = await conn.QueryFirstOrDefaultAsync<string>(
            """
            SELECT ResultJson FROM ExperimentRuns
            WHERE ExperimentId = @Id AND ResultJson IS NOT NULL
            ORDER BY StartedAt DESC LIMIT 1
            """,
            new { Id = experimentId });
        return json is null ? null : JsonSerializer.Deserialize<ExperimentResult>(json, JsonOpts);
    }

    public async Task<IReadOnlySet<int>> GetExperimentIdsWithResultsAsync()
    {
        await using var conn = dbFactory.CreateConnection();
        var ids = await conn.QueryAsync<int>(
            "SELECT DISTINCT ExperimentId FROM ExperimentRuns WHERE ResultJson IS NOT NULL");
        return ids.ToHashSet();
    }

    private static ExperimentDefinition Deserialize(long id, string json)
    {
        var def = JsonSerializer.Deserialize<ExperimentDefinition>(json, JsonOpts)
                  ?? new ExperimentDefinition();
        def.Id = (int)id;
        return def;
    }

    private sealed record DbRow(long Id, string Name, string Purpose, string CreatedAt, string DefinitionJson);
}
