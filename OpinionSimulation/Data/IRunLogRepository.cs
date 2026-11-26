using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

public interface IRunLogRepository
{
    Task<int> CreateAsync(int configId, string logFilePath);
    Task UpdateStatusAsync(int runLogId, string status, RunResult? result = null);
    Task<IReadOnlyList<RunLogEntry>> GetAllRecentAsync(int limit = 50);
    Task<IReadOnlyList<RunLogEntry>> GetByConfigAsync(int configId);
    Task<RunResult?> GetRunResultAsync(int runLogId);
    Task DeleteByConfigAsync(int configId);
}
