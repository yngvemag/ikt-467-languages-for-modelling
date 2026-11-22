namespace OpinionSimulation.Models;

public sealed class SimulationRun
{
    public required ExperimentConfiguration Configuration { get; init; }
    public DateTime StartedAt { get; init; } = DateTime.UtcNow;
    public DateTime? FinishedAt { get; set; }
    public string Status { get; set; } = "running";
    public RunResult? Result { get; set; }
}
