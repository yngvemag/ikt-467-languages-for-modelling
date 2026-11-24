using OpinionSimulation.Data;
using OpinionSimulation.Logging;
using OpinionSimulation.Models;
using OpinionSimulation.Simulation;

namespace OpinionSimulation.Services;

public sealed class SimulationOrchestrator(
    IEnumerable<IModelRun> models,
    IRunLogRepository runLogRepo,
    IRunLogger runLogger,
    IWebHostEnvironment env)
{
    private readonly IReadOnlyList<IModelRun> _models = models.ToList();

    public ISteppable? SteppableModel { get; private set; }

    public void ConfigureForStepMode(ExperimentConfiguration config, string modelName)
    {
        var model = _models.FirstOrDefault(m => m.ModelName == modelName)
            ?? throw new InvalidOperationException($"Model '{modelName}' not found.");
        model.Configure(config);
        if (model is ISteppable s) { s.InitStep(); SteppableModel = s; }
    }

    public IReadOnlyList<string> ModelNames =>
        _models.Select(m => m.ModelName).ToList();

    public async Task<RunResult> RunAsync(
        ExperimentConfiguration config,
        string modelName,
        IProgress<SimulationProgress> progress,
        CancellationToken ct)
    {
        var model = _models.FirstOrDefault(m => m.ModelName == modelName)
            ?? throw new InvalidOperationException($"Model '{modelName}' not found.");

        model.Configure(config);

        string logsDir = Path.Combine(env.ContentRootPath, "logs");
        Directory.CreateDirectory(logsDir);
        string safeName = string.Join("_", config.Name.Split(Path.GetInvalidFileNameChars()));
        string logFile = Path.Combine(logsDir, $"run_{safeName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.log");

        // If config is not yet persisted, skip DB logging
        int runLogId = 0;
        if (config.Id > 0)
            runLogId = await runLogRepo.CreateAsync(config.Id, logFile);

        try
        {
            runLogger.BeginRun(logFile, config);
            await Task.Run(() => model.StartAsync(progress, ct), ct);
            model.Log(runLogger);

            var result = model.GetResult();

            if (runLogId > 0)
                await runLogRepo.UpdateStatusAsync(runLogId, "completed", result);

            return result;
        }
        catch (OperationCanceledException)
        {
            if (runLogId > 0)
                await runLogRepo.UpdateStatusAsync(runLogId, "failed");
            throw;
        }
        catch
        {
            if (runLogId > 0)
                await runLogRepo.UpdateStatusAsync(runLogId, "failed");
            throw;
        }
    }
}
