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
    }
}
