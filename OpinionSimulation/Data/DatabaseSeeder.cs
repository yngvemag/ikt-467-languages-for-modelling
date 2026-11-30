using Dapper;
using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

/// <summary>
/// Seeds the database with the standard set of experiments (correctness + explore).
/// Each experiment is inserted only once — if a row with the same Name already exists
/// it is left untouched, so re-running the app never duplicates data.
/// </summary>
public sealed class DatabaseSeeder(IDbConnectionFactory dbFactory, IExperimentRepository repo)
{
    public async Task SeedAsync()
    {
        await using var conn = dbFactory.CreateConnection();
        var existingNames = (await conn.QueryAsync<string>("SELECT Name FROM Experiments"))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var def in BuildExperiments())
        {
            if (!existingNames.Contains(def.Name))
                await repo.SaveAsync(def);
        }
    }

    // ── Experiment definitions ────────────────────────────────────────────────

    private static IEnumerable<ExperimentDefinition> BuildExperiments()
    {
        yield return OrdinaryUpdate();
        yield return ThresholdBoundary();
        yield return InfluencerPushesAgent();
        yield return ThresholdSweep();
        yield return MuEffect();
        yield return InfluencerEffectiveness();
        yield return InfluencerReach();
    }

    // ── Correctness 1 ────────────────────────────────────────────────────────
    // Canonical A/B/C scenario from assignment 07.
    // d=0.15, mu=0.30, scripted pair A+B → expect A=0.236, B=0.284, C unchanged.
    private static ExperimentDefinition OrdinaryUpdate() => new()
    {
        Name         = "ordinary update",
        Purpose      = ExperimentPurpose.Correctness,
        RepeatCount  = 1,
        SeedStrategy = SeedStrategy.Fixed,
        BaseSeed     = 17,
        Variants     =
        [
            new ExperimentVariant
            {
                VariantName = "baseline",
                Configuration = new ExperimentConfiguration
                {
                    Name                = "ordinary update – baseline",
                    PopulationSize      = 3,
                    Steps               = 1,
                    Seed                = 17,
                    ConfidenceThreshold = 0.15,
                    ConvergenceRate     = 0.30,
                    InfluencerCount     = 0,
                    ScriptedPairA       = 0,
                    ScriptedPairB       = 1,
                    InitialOpinions     = [0.20, 0.32, 0.84],
                    RecordForReplay     = true,
                    RecordSnapshots     = false,
                    ClusterTolerance    = 0.01
                },
                ExpectedOpinions    = new Dictionary<int, double> { [0] = 0.236, [1] = 0.284, [2] = 0.84 },
                ExpectedInteraction = true
            }
        ]
    };

    // ── Correctness 2 ────────────────────────────────────────────────────────
    // Gap exactly equals d → strict inequality fails → no interaction.
    private static ExperimentDefinition ThresholdBoundary() => new()
    {
        Name         = "threshold boundary — no interaction",
        Purpose      = ExperimentPurpose.Correctness,
        RepeatCount  = 1,
        SeedStrategy = SeedStrategy.Fixed,
        BaseSeed     = 42,
        Variants     =
        [
            new ExperimentVariant
            {
                VariantName = "boundary",
                Configuration = new ExperimentConfiguration
                {
                    Name                = "threshold boundary – boundary",
                    PopulationSize      = 2,
                    Steps               = 1,
                    Seed                = 42,
                    ConfidenceThreshold = 0.15,
                    ConvergenceRate     = 0.30,
                    InfluencerCount     = 0,
                    ScriptedPairA       = 0,
                    ScriptedPairB       = 1,
                    InitialOpinions     = [0.00, 0.15],
                    RecordForReplay     = true,
                    RecordSnapshots     = false,
                    ClusterTolerance    = 0.01
                },
                // Gap = 0.15, NOT strictly less than d=0.15 → no change
                ExpectedOpinions    = new Dictionary<int, double> { [0] = 0.00, [1] = 0.15 },
                ExpectedInteraction = false
            }
        ]
    };

    // ── Correctness 3 ────────────────────────────────────────────────────────
    // Influencer at 0.90 (threshold 0.60) reaches ordinary agent at 0.40.
    // Gap = 0.50 < 0.60 → interaction; strength 0.80 → agent moves to 0.80.
    // new ordinary = 0.40 + 0.80 * (0.90 − 0.40) = 0.80
    // influencer stays at 0.90 (resistance = 0)
    private static ExperimentDefinition InfluencerPushesAgent() => new()
    {
        Name         = "influencer pushes agent",
        Purpose      = ExperimentPurpose.Correctness,
        RepeatCount  = 1,
        SeedStrategy = SeedStrategy.Fixed,
        BaseSeed     = 42,
        Variants     =
        [
            new ExperimentVariant
            {
                VariantName = "influencer",
                Configuration = new ExperimentConfiguration
                {
                    Name                   = "influencer pushes – influencer",
                    // 2 total: 1 ordinary (index 0) + 1 influencer (index 1)
                    PopulationSize         = 2,
                    Steps                  = 1,
                    Seed                   = 42,
                    ConfidenceThreshold    = 0.15,
                    ConvergenceRate        = 0.30,
                    InfluencerCount        = 1,
                    InfluencerTarget       = 0.90,
                    InfluencerThreshold    = 0.60,
                    InfluencerStrength     = 0.80,
                    InfluencerResistance   = 0.00,
                    ScriptedPairA          = 0,       // ordinary
                    ScriptedPairB          = 1,       // influencer
                    InitialOpinions        = [0.40],  // only the 1 ordinary agent
                    RecordForReplay        = true,
                    RecordSnapshots        = false,
                    ClusterTolerance       = 0.01
                },
                // agent 0 (ordinary): 0.40 + 0.80*(0.90−0.40) = 0.80
                // agent 1 (influencer): stays at 0.90
                ExpectedOpinions    = new Dictionary<int, double> { [0] = 0.80, [1] = 0.90 },
                ExpectedInteraction = true
            }
        ]
    };

    // ── Explore 4 ────────────────────────────────────────────────────────────
    // Core Deffuant result: low d → many clusters, high d → consensus.
    // Four variants sweep d over [0.05, 0.15, 0.30, 0.50].
    private static ExperimentDefinition ThresholdSweep() => new()
    {
        Name         = "threshold sweep",
        Purpose      = ExperimentPurpose.Explore,
        RepeatCount  = 20,
        SeedStrategy = SeedStrategy.Distinct,
        BaseSeed     = 1000,
        Variants     =
        [
            ExploreVariant("d=0.05", d: 0.05),
            ExploreVariant("d=0.15", d: 0.15),
            ExploreVariant("d=0.30", d: 0.30),
            ExploreVariant("d=0.50", d: 0.50),
        ]
    };

    // ── Explore 5 ────────────────────────────────────────────────────────────
    // Does mu (convergence rate) affect final clusters or only convergence speed?
    // Deffuant theory: mu changes speed, not final cluster count.
    private static ExperimentDefinition MuEffect() => new()
    {
        Name         = "mu effect",
        Purpose      = ExperimentPurpose.Explore,
        RepeatCount  = 20,
        SeedStrategy = SeedStrategy.Distinct,
        BaseSeed     = 2000,
        Variants     =
        [
            ExploreVariant("mu=0.10", mu: 0.10),
            ExploreVariant("mu=0.30", mu: 0.30),
            ExploreVariant("mu=0.50", mu: 0.50),
        ]
    };

    // ── Explore 6 ────────────────────────────────────────────────────────────
    // Does an influencer at target=0.90 measurably shift the population mean?
    private static ExperimentDefinition InfluencerEffectiveness() => new()
    {
        Name         = "influencer effectiveness",
        Purpose      = ExperimentPurpose.Explore,
        RepeatCount  = 30,
        SeedStrategy = SeedStrategy.Distinct,
        BaseSeed     = 3000,
        Variants     =
        [
            ExploreVariant("no influencer", influencerCount: 0),
            ExploreVariant("1 influencer",  influencerCount: 1,
                           influencerTarget: 0.90, influencerThreshold: 0.60,
                           influencerStrength: 0.80)
        ]
    };

    // ── Explore 7 ────────────────────────────────────────────────────────────
    // Wider influencer reach → more agents influenced.
    // From assignment 07 "influencer reach" sample experiment.
    private static ExperimentDefinition InfluencerReach() => new()
    {
        Name         = "influencer reach",
        Purpose      = ExperimentPurpose.Explore,
        RepeatCount  = 30,
        SeedStrategy = SeedStrategy.Distinct,
        BaseSeed     = 4000,
        Variants     =
        [
            ExploreVariant("narrow (0.35)", influencerCount: 1,
                           influencerTarget: 0.90, influencerThreshold: 0.35,
                           influencerStrength: 0.80),
            ExploreVariant("wide (0.60)",   influencerCount: 1,
                           influencerTarget: 0.90, influencerThreshold: 0.60,
                           influencerStrength: 0.80)
        ]
    };

    // ── Helper ───────────────────────────────────────────────────────────────

    private static ExperimentVariant ExploreVariant(
        string name,
        double d                   = 0.20,
        double mu                  = 0.30,
        int    populationSize      = 100,
        int    steps               = 20_000,
        int    influencerCount     = 0,
        double influencerTarget    = 0.90,
        double influencerThreshold = 0.60,
        double influencerStrength  = 0.80) => new()
    {
        VariantName   = name,
        Configuration = new ExperimentConfiguration
        {
            Name                       = name,
            PopulationSize             = populationSize,
            Steps                      = steps,
            ConfidenceThreshold        = d,
            ConvergenceRate            = mu,
            InfluencerCount            = influencerCount,
            InfluencerTarget           = influencerTarget,
            InfluencerThreshold        = influencerThreshold,
            InfluencerStrength         = influencerStrength,
            InfluencerResistance       = 0.00,
            ClusterTolerance           = 0.01,
            SnapshotInterval           = 500,
            RecordSnapshots            = true,
            RecordForReplay            = false,
            InfluencedSuccessTolerance = 0.10
        }
    };
}
