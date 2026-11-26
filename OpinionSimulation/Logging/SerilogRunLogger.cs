using OpinionSimulation.Models;
using Serilog;
using Serilog.Core;

namespace OpinionSimulation.Logging;

public sealed class SerilogRunLogger : IRunLogger
{
    private Serilog.ILogger _logger = Logger.None;

    public void BeginRun(string logFilePath, ExperimentConfiguration config)
    {
        _logger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .WriteTo.File(logFilePath, outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj}{NewLine}{Exception}")
            .CreateLogger();

        _logger.Information("Run started. Config: {@Config}", new
        {
            config.Name,
            config.PopulationSize,
            config.Steps,
            config.Seed,
            config.ConfidenceThreshold,
            config.ConvergenceRate,
            config.InfluencerCount,
            config.InfluencerTarget,
            config.InfluencerThreshold,
            config.InfluencerStrength
        });
    }

    public void LogStep(int step, RecordedState state)
    {
        _logger.Information(
            "Step {Step}: mean={Mean:F4}, clusters={Clusters}",
            step, state.MeanOpinion, state.ClusterCount);
    }

    public void LogEncounter(Encounter encounter)
    {
        _logger.Debug(
            "Step {Step}: agents {A} ({OA:F4}→{NA:F4}) and {B} ({OB:F4}→{NB:F4}) interacted={Interacted}",
            encounter.Step,
            encounter.AgentAId, encounter.OpinionABefore, encounter.OpinionAAfter,
            encounter.AgentBId, encounter.OpinionBBefore, encounter.OpinionBAfter,
            encounter.Interacted);
    }

    public void LogRunEnd(RunResult result)
    {
        _logger.Information(
            "Run completed in {Duration:g}. Steps={Steps}, MeanOpinion={Mean:F4}, Clusters={Clusters}, Influenced={Influenced}",
            result.Duration, result.TotalSteps, result.FinalMeanOpinion, result.ClusterCount, result.InfluencedCount);

        foreach (var cluster in result.Clusters)
        {
            _logger.Information("  Cluster: center={Center:F4}, size={Size}", cluster.Center, cluster.Size);
        }

        if (_logger is IDisposable d)
            d.Dispose();
    }
}
