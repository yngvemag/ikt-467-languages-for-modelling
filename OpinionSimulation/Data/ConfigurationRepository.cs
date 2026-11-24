using System.Text.Json;
using Dapper;
using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

public sealed class ConfigurationRepository(IDbConnectionFactory dbFactory) : IConfigurationRepository
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

    public async Task<IReadOnlyList<ExperimentConfiguration>> GetAllAsync()
    {
        await using var conn = dbFactory.CreateConnection();
        var rows = await conn.QueryAsync<DbRow>(
            "SELECT Id, Name, Description, CreatedAt, ConfigJson FROM Configurations ORDER BY CreatedAt DESC");
        return rows.Select(Deserialize).ToList();
    }

    public async Task<ExperimentConfiguration?> GetByIdAsync(int id)
    {
        await using var conn = dbFactory.CreateConnection();
        var row = await conn.QueryFirstOrDefaultAsync<DbRow>(
            "SELECT Id, Name, Description, CreatedAt, ConfigJson FROM Configurations WHERE Id = @Id",
            new { Id = id });
        return row is null ? null : Deserialize(row);
    }

    public async Task<int> SaveAsync(ExperimentConfiguration config)
    {
        await using var conn = dbFactory.CreateConnection();
        string json = JsonSerializer.Serialize(config, JsonOptions);

        if (config.Id == 0)
        {
            config.CreatedAt = DateTime.UtcNow;
            var id = await conn.ExecuteScalarAsync<long>(
                """
                INSERT INTO Configurations (Name, Description, CreatedAt, ConfigJson)
                VALUES (@Name, @Description, @CreatedAt, @ConfigJson);
                SELECT last_insert_rowid();
                """,
                new
                {
                    config.Name,
                    config.Description,
                    CreatedAt = config.CreatedAt.ToString("O"),
                    ConfigJson = json
                });
            config.Id = (int)id;
            return config.Id;
        }
        else
        {
            await conn.ExecuteAsync(
                """
                UPDATE Configurations
                SET Name = @Name, Description = @Description, ConfigJson = @ConfigJson
                WHERE Id = @Id
                """,
                new { config.Name, config.Description, ConfigJson = json, config.Id });
            return config.Id;
        }
    }

    public async Task DeleteAsync(int id)
    {
        await using var conn = dbFactory.CreateConnection();
        await conn.ExecuteAsync("DELETE FROM Configurations WHERE Id = @Id", new { Id = id });
    }

    private static ExperimentConfiguration Deserialize(DbRow row)
    {
        var config = JsonSerializer.Deserialize<ExperimentConfiguration>(row.ConfigJson, JsonOptions)
            ?? new ExperimentConfiguration();
        config.Id = (int)row.Id;
        config.Name = row.Name;
        config.Description = row.Description;
        config.CreatedAt = DateTime.Parse(row.CreatedAt);
        return config;
    }

    // SQLite returns INTEGER columns as long — use long Id to match.
    private sealed record DbRow(long Id, string Name, string? Description, string CreatedAt, string ConfigJson);
}
