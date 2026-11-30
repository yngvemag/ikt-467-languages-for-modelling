namespace OpinionSimulation.Data;

public sealed class DatabaseInitializer(IDbConnectionFactory dbFactory)
{
    public async Task InitializeAsync()
    {
        await using var conn = dbFactory.CreateConnection();
        await conn.OpenAsync();

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Configurations (
                Id          INTEGER PRIMARY KEY AUTOINCREMENT,
                Name        TEXT    NOT NULL,
                Description TEXT,
                CreatedAt   TEXT    NOT NULL,
                ConfigJson  TEXT    NOT NULL
            );

            CREATE TABLE IF NOT EXISTS RunLogs (
                Id              INTEGER PRIMARY KEY AUTOINCREMENT,
                ConfigurationId INTEGER NOT NULL REFERENCES Configurations(Id),
                StartedAt       TEXT    NOT NULL,
                FinishedAt      TEXT,
                LogFilePath     TEXT    NOT NULL,
                Status          TEXT    NOT NULL,
                ResultJson      TEXT
            );
            """;
        await cmd.ExecuteNonQueryAsync();

        // ── Experiment language tables ────────────────────────────
        await using var expCmd = conn.CreateCommand();
        expCmd.CommandText = """
            CREATE TABLE IF NOT EXISTS Experiments (
                Id           INTEGER PRIMARY KEY AUTOINCREMENT,
                Name         TEXT    NOT NULL,
                Purpose      TEXT    NOT NULL,
                RepeatCount  INTEGER NOT NULL DEFAULT 1,
                SeedStrategy TEXT    NOT NULL DEFAULT 'Distinct',
                BaseSeed     INTEGER NOT NULL DEFAULT 1000,
                CreatedAt    TEXT    NOT NULL,
                DefinitionJson TEXT  NOT NULL
            );

            CREATE TABLE IF NOT EXISTS ExperimentRuns (
                Id           INTEGER PRIMARY KEY AUTOINCREMENT,
                ExperimentId INTEGER NOT NULL REFERENCES Experiments(Id),
                StartedAt    TEXT    NOT NULL,
                FinishedAt   TEXT,
                Status       TEXT    NOT NULL DEFAULT 'running',
                ResultJson   TEXT
            );
            """;
        await expCmd.ExecuteNonQueryAsync();

        // Migrations: add binary blob columns if not present (safe to run repeatedly).
        await AddColumnIfMissingAsync(conn, "RunLogs", "EncountersBlob", "BLOB");
        await AddColumnIfMissingAsync(conn, "RunLogs", "SnapshotsBlob",  "BLOB");
    }

    private static async Task AddColumnIfMissingAsync(
        System.Data.Common.DbConnection conn, string table, string column, string type)
    {
        await using var check = conn.CreateCommand();
        check.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{table}') WHERE name='{column}'";
        var exists = (long)(await check.ExecuteScalarAsync() ?? 0L) > 0;
        if (!exists)
        {
            await using var alter = conn.CreateCommand();
            alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {type}";
            await alter.ExecuteNonQueryAsync();
        }
    }
}
