using System.Data.Common;

namespace OpinionSimulation.Data;

/// <summary>
/// Abstracts database connection creation so the storage backend can be swapped
/// without touching repositories (e.g., SQLite → PostgreSQL).
/// </summary>
public interface IDbConnectionFactory
{
    DbConnection CreateConnection();
}
