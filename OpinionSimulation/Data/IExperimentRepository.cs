using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

public interface IExperimentRepository
{
    Task<IReadOnlyList<ExperimentDefinition>> GetAllAsync();
    Task<ExperimentDefinition?> GetByIdAsync(int id);
    Task<int> SaveAsync(ExperimentDefinition experiment);
    Task DeleteAsync(int id);
    Task<int> SaveRunResultAsync(int experimentId, ExperimentResult result);
    Task<ExperimentResult?> GetLatestRunResultAsync(int experimentId);
    /// <summary>Returns IDs of all experiments that have at least one saved result.</summary>
    Task<IReadOnlySet<int>> GetExperimentIdsWithResultsAsync();
}
