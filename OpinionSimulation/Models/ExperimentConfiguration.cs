using System.ComponentModel.DataAnnotations;

namespace OpinionSimulation.Models;

public sealed class ExperimentConfiguration
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = "New configuration";

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ── Simulation parameters ──

    [Range(2, 1_000_000)]
    public int PopulationSize { get; set; } = 100;

    [Range(1, 10_000_000)]
    public int Steps { get; set; } = 1_000;

    public int? Seed { get; set; } = 42;

    [Range(0.0, 1.0)]
    public double ConfidenceThreshold { get; set; } = 0.15;

    [Range(double.Epsilon, 0.5)]
    public double ConvergenceRate { get; set; } = 0.50;

    [Range(0, 999_999)]
    public int InfluencerCount { get; set; } = 1;

    [Range(0.0, 1.0)]
    public double InfluencerTarget { get; set; } = 0.90;

    [Range(0.0, 1.0)]
    public double InfluencerThreshold { get; set; } = 0.60;

    [Range(0.0, 1.0)]
    public double InfluencerStrength { get; set; } = 0.80;

    /// <summary>
    /// How much the influencer shifts toward the interacting agent per encounter (0 = fixed target).
    /// </summary>
    [Range(0.0, 0.5)]
    public double InfluencerResistance { get; set; } = 0.0;

    [Range(0.0, 1.0)]
    public double ClusterTolerance { get; set; } = 0.01;

    [Range(1, 10_000_000)]
    public int SnapshotInterval { get; set; } = 100;

    public bool RecordSnapshots { get; set; } = true;

    /// <summary>
    /// When true, every encounter (interacted or not) and the initial agent states are stored
    /// in the run result so the run can later be replayed step-by-step.
    /// Log files for replay-enabled runs are prefixed with "replay_" for easy identification.
    /// </summary>
    public bool RecordForReplay { get; set; }

    // ── Experiment language support ──

    /// <summary>
    /// Explicit initial opinions for ordinary agents (index 0 … PopulationSize-InfluencerCount-1).
    /// When null, opinions are drawn from the seeded RNG.
    /// Corresponds to: initial explicit { A:0.20, B:0.32, … }
    /// </summary>
    public List<double>? InitialOpinions { get; set; }

    /// <summary>
    /// Forces a specific agent pair for every step (0-based population index).
    /// When null, pairs are chosen at random.
    /// Corresponds to: pairs scripted(A, B)
    /// </summary>
    public int? ScriptedPairA { get; set; }

    /// <inheritdoc cref="ScriptedPairA"/>
    public int? ScriptedPairB { get; set; }

    /// <summary>
    /// Distance from InfluencerTarget within which an ordinary agent is counted as "influenced"
    /// in the final result. Distinct from InfluencerThreshold (which governs interaction range).
    /// Corresponds to: targetTolerance in the domain model.
    /// </summary>
    [Range(0.0, 1.0)]
    public double InfluencedSuccessTolerance { get; set; } = 0.10;
}
