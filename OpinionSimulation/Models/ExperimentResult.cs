namespace OpinionSimulation.Models;

/// <summary>
/// Aggregated result for a complete experiment (all variants × all seeds).
/// </summary>
public sealed class ExperimentResult
{
    public string ExperimentName { get; set; } = "";
    public ExperimentPurpose Purpose { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime FinishedAt { get; set; }
    public TimeSpan Duration => FinishedAt > StartedAt ? FinishedAt - StartedAt : TimeSpan.Zero;

    /// <summary>True when no assertion failures were recorded (correctness experiments).</summary>
    public bool AssertionsPassed { get; set; }

    public List<AssertionFailure> AssertionFailures { get; set; } = [];
    public List<VariantResult> VariantResults { get; set; } = [];
}

/// <summary>Aggregated stats across all seeds for one variant.</summary>
public sealed class VariantResult
{
    public string VariantName { get; set; } = "";
    public int RunCount { get; set; }

    // ── Distribution of final mean opinions ──
    public double MeanOfMeans { get; set; }
    public double StdDevOfMeans { get; set; }
    public double MinMean { get; set; }
    public double MaxMean { get; set; }

    public double MeanClusterCount { get; set; }

    /// <summary>Final mean opinion from each individual run (one per seed).</summary>
    public List<double> FinalMeansPerRun { get; set; } = [];

    /// <summary>Cluster count from each individual run.</summary>
    public List<int> ClusterCountsPerRun { get; set; } = [];

    // ── Per-run data for graphical clustering visualisation ──

    /// <summary>Population size; used to compute relative cluster widths in charts.</summary>
    public int PopulationSize { get; set; }

    /// <summary>
    /// Cluster list per run — one <see cref="OpinionCluster"/> list per seed.
    /// Used to draw the per-run cluster-strip map and aggregate density dot chart.
    /// </summary>
    public List<List<OpinionCluster>> ClustersPerRun { get; set; } = [];

    /// <summary>
    /// Full final opinion list per run — only populated when PopulationSize ≤ 500
    /// to keep memory usage reasonable. Used for the aggregate distribution histogram.
    /// </summary>
    public List<List<double>> FinalOpinionsPerRun { get; set; } = [];
}

/// <summary>One failed correctness assertion.</summary>
public sealed class AssertionFailure
{
    public string VariantName { get; set; } = "";
    public string Message { get; set; } = "";
}
