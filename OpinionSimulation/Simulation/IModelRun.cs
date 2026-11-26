using OpinionSimulation.Logging;
using OpinionSimulation.Models;

namespace OpinionSimulation.Simulation;

public interface IModelRun
{
    string ModelName { get; }
    TimeMode TimeMode { get; }
    void Configure(ExperimentConfiguration config);
    Task StartAsync(IProgress<SimulationProgress> progress, CancellationToken ct);
    Task StopAsync();
    void Log(IRunLogger logger);
    RunResult GetResult();
}

public enum TimeMode { Discrete, Continuous }

public interface ISteppable
{
    int CurrentStep { get; }
    int TotalSteps { get; }
    bool IsComplete { get; }
    IReadOnlyList<AgentState> CurrentAgentStates { get; }
    Encounter? LastEncounter { get; }

    // Two-phase sub-step API
    // PrepareStepAsync: selects the two agents and calculates the outcome
    //   without changing any opinions. PreviewedEncounter holds before+expected-after.
    // CommitMeetingAsync: applies the prepared outcome and advances CurrentStep.
    bool HasPendingMeeting { get; }
    Encounter? PreviewedEncounter { get; }
    Task PrepareStepAsync(int? watchedAgentId = null);
    Task CommitMeetingAsync();

    void InitStep();
    Task StepOnceAsync();     // convenience: PrepareStepAsync + CommitMeetingAsync

    bool CanStepBack { get; }
    Task StepBackAsync();

    /// <summary>Jump directly to a specific step, re-applying all encounters from initial state.
    /// Clears step history. targetStep is clamped to [0, TotalSteps].</summary>
    Task SeekToStepAsync(int targetStep);
}

public record SimulationProgress(
    int Step,
    int TotalSteps,
    double MeanOpinion,
    int ClusterCount,
    IReadOnlyList<double>? Opinions = null);
