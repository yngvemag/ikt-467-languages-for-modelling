using OpinionSimulation.Models;
using OpinionSimulation.Simulation;

namespace OpinionSimulation.Services;

/// <summary>
/// Runs an ExperimentDefinition: iterates all variants × seeds, aggregates results,
/// and checks correctness assertions.
/// Corresponds to the "repeat N seeds" + "compare" clauses from assignment 07.
/// </summary>
public sealed class ExperimentRunner
{
    public async Task<ExperimentResult> RunAsync(
        ExperimentDefinition def,
        IProgress<string>? progress = null,
        CancellationToken ct = default)
    {
        var result = new ExperimentResult
        {
            ExperimentName = def.Name,
            Purpose        = def.Purpose,
            StartedAt      = DateTime.UtcNow
        };

        int totalRuns = def.Variants.Count * def.RepeatCount;
        int runsDone  = 0;

        foreach (var variant in def.Variants)
        {
            var variantResult = new VariantResult
            {
                VariantName    = variant.VariantName,
                PopulationSize = variant.Configuration.PopulationSize
            };

            for (int rep = 0; rep < def.RepeatCount; rep++)
            {
                ct.ThrowIfCancellationRequested();

                var config = Clone(variant.Configuration);
                config.Seed = GetSeed(def, rep);

                // Correctness experiments need encounter data for the interaction assertion
                if (def.Purpose == ExperimentPurpose.Correctness)
                    config.RecordForReplay = true;

                var model = new DiscreteOpinionModel();
                model.Configure(config);
                await model.StartAsync(new Progress<SimulationProgress>(_ => { }), ct);
                var runResult = model.GetResult();

                variantResult.FinalMeansPerRun.Add(runResult.FinalMeanOpinion);
                variantResult.ClusterCountsPerRun.Add(runResult.ClusterCount);
                variantResult.ClustersPerRun.Add(runResult.Clusters.ToList());
                if (config.PopulationSize <= 500)
                    variantResult.FinalOpinionsPerRun.Add(runResult.FinalOpinions.ToList());

                if (def.Purpose == ExperimentPurpose.Correctness)
                    CheckAssertions(variant, runResult, result);

                runsDone++;
                progress?.Report(
                    $"[{runsDone}/{totalRuns}] Variant '{variant.VariantName}' repeat {rep + 1}/{def.RepeatCount}");

                await Task.Yield(); // keep UI responsive
            }

            AggregateVariant(variantResult);
            result.VariantResults.Add(variantResult);
        }

        result.FinishedAt      = DateTime.UtcNow;
        result.AssertionsPassed = result.AssertionFailures.Count == 0;
        return result;
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void CheckAssertions(ExperimentVariant variant, RunResult run, ExperimentResult result)
    {
        if (variant.ExpectedOpinions != null)
        {
            foreach (var (idx, expected) in variant.ExpectedOpinions)
            {
                if (idx >= run.FinalOpinions.Count)
                {
                    result.AssertionFailures.Add(new AssertionFailure
                    {
                        VariantName = variant.VariantName,
                        Message     = $"Agent {idx}: out of range (population has {run.FinalOpinions.Count} agents)"
                    });
                    continue;
                }

                double actual = run.FinalOpinions[idx];
                if (Math.Abs(actual - expected) > 1e-9)
                {
                    result.AssertionFailures.Add(new AssertionFailure
                    {
                        VariantName = variant.VariantName,
                        Message     = $"Agent {idx}: expected {expected:F6}, got {actual:F6} (Δ={Math.Abs(actual - expected):E2})"
                    });
                }
            }
        }

        if (variant.ExpectedInteraction.HasValue && run.Encounters is { Count: > 0 })
        {
            bool actualInteracted = run.Encounters.Any(e => e.Interacted);
            if (actualInteracted != variant.ExpectedInteraction.Value)
            {
                result.AssertionFailures.Add(new AssertionFailure
                {
                    VariantName = variant.VariantName,
                    Message     = $"ExpectedInteraction={variant.ExpectedInteraction.Value}, actual={actualInteracted}"
                });
            }
        }
    }

    private static void AggregateVariant(VariantResult v)
    {
        var means = v.FinalMeansPerRun;
        v.RunCount = means.Count;
        if (means.Count == 0) return;

        v.MeanOfMeans      = means.Average();
        v.MinMean          = means.Min();
        v.MaxMean          = means.Max();
        v.StdDevOfMeans    = StdDev(means);
        v.MeanClusterCount = v.ClusterCountsPerRun.Count > 0
            ? v.ClusterCountsPerRun.Average()
            : 0;
    }

    private static int GetSeed(ExperimentDefinition def, int repeatIndex) =>
        def.SeedStrategy == SeedStrategy.Fixed ? def.BaseSeed : def.BaseSeed + repeatIndex;

    private static ExperimentConfiguration Clone(ExperimentConfiguration c) => new()
    {
        Name                    = c.Name,
        Description             = c.Description,
        CreatedAt               = c.CreatedAt,
        PopulationSize          = c.PopulationSize,
        Steps                   = c.Steps,
        Seed                    = c.Seed,
        ConfidenceThreshold     = c.ConfidenceThreshold,
        ConvergenceRate         = c.ConvergenceRate,
        InfluencerCount         = c.InfluencerCount,
        InfluencerTarget        = c.InfluencerTarget,
        InfluencerThreshold     = c.InfluencerThreshold,
        InfluencerStrength      = c.InfluencerStrength,
        InfluencerResistance    = c.InfluencerResistance,
        ClusterTolerance        = c.ClusterTolerance,
        SnapshotInterval        = c.SnapshotInterval,
        RecordSnapshots         = c.RecordSnapshots,
        RecordForReplay         = c.RecordForReplay,
        InitialOpinions         = c.InitialOpinions,
        ScriptedPairA           = c.ScriptedPairA,
        ScriptedPairB           = c.ScriptedPairB,
        InfluencedSuccessTolerance = c.InfluencedSuccessTolerance
    };

    private static double StdDev(IReadOnlyList<double> values)
    {
        if (values.Count <= 1) return 0;
        double mean = values.Average();
        return Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1));
    }
}
