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

    public bool RecordEncounterHistory { get; set; }

    /// <summary>
    /// When true, every encounter (interacted or not) and the initial agent states are stored
    /// in the run result so the run can later be replayed step-by-step.
    /// Log files for replay-enabled runs are prefixed with "replay_" for easy identification.
    /// </summary>
    public bool RecordForReplay { get; set; }
}
