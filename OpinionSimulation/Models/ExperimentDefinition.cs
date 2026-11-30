using System.ComponentModel.DataAnnotations;

namespace OpinionSimulation.Models;

/// <summary>
/// Top-level experiment description: groups variants, controls repetition and seed strategy.
/// Corresponds to the outer "experiment" block in the experiment language (assignment 07).
/// </summary>
public sealed class ExperimentDefinition
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Name { get; set; } = "New Experiment";

    public string? Description { get; set; }

    /// <summary>
    /// Correctness: check model rules against expected values.
    /// Explore: compare distributions across variants.
    /// </summary>
    public ExperimentPurpose Purpose { get; set; } = ExperimentPurpose.Explore;

    /// <summary>How many times to run each variant (repeat N seeds …).</summary>
    [Range(1, 1000)]
    public int RepeatCount { get; set; } = 1;

    /// <summary>
    /// Fixed: all repeats share BaseSeed.
    /// Distinct: repeat i uses seed BaseSeed + i.
    /// </summary>
    public SeedStrategy SeedStrategy { get; set; } = SeedStrategy.Distinct;

    public int BaseSeed { get; set; } = 1000;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>One or more model variants to run (variant baseline { … }).</summary>
    public List<ExperimentVariant> Variants { get; set; } = [];
}

/// <summary>
/// One variant block: a fully-specified configuration plus optional correctness assertions.
/// </summary>
public sealed class ExperimentVariant
{
    [Required, MaxLength(100)]
    public string VariantName { get; set; } = "baseline";

    /// <summary>Complete run configuration for this variant (initial, steps, parameters, pairs).</summary>
    public ExperimentConfiguration Configuration { get; set; } = new();

    /// <summary>
    /// For correctness experiments: expected final opinion per agent index (0-based).
    /// E.g. { [0] = 0.236, [1] = 0.284 } → "expect A=0.236, B=0.284".
    /// </summary>
    public Dictionary<int, double>? ExpectedOpinions { get; set; }

    /// <summary>
    /// For correctness experiments: whether at least one interaction is expected.
    /// Corresponds to "expect … updated=true/false".
    /// </summary>
    public bool? ExpectedInteraction { get; set; }
}

public enum ExperimentPurpose { Correctness, Explore }
public enum SeedStrategy { Fixed, Distinct }
