using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

public interface IConfigurationRepository
{
    Task<IReadOnlyList<ExperimentConfiguration>> GetAllAsync();
    Task<ExperimentConfiguration?> GetByIdAsync(int id);
    Task<int> SaveAsync(ExperimentConfiguration config);
    Task DeleteAsync(int id);
}
