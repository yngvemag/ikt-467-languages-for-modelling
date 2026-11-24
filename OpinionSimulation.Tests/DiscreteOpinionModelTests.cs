using Xunit;
using OpinionSimulation.Models;
using OpinionSimulation.Simulation;

namespace OpinionSimulation.Tests;

public sealed class DiscreteOpinionModelTests
{
    private static ExperimentConfiguration DefaultConfig(int seed = 42) => new()
    {
        Name = "Test",
        PopulationSize = 50,
        Steps = 500,
        Seed = seed,
        ConfidenceThreshold = 0.3,
        ConvergenceRate = 0.5,
        InfluencerCount = 0,
        ClusterTolerance = 0.05,
        SnapshotInterval = 100,
        RecordSnapshots = true,
        RecordEncounterHistory = false
    };

    [Fact]
    public async Task SameSeeds_ProduceSameResult()
    {
        var model1 = new DiscreteOpinionModel();
        var model2 = new DiscreteOpinionModel();
        model1.Configure(DefaultConfig(seed: 123));
        model2.Configure(DefaultConfig(seed: 123));

        var noProgress = new Progress<SimulationProgress>(_ => { });
        await model1.StartAsync(noProgress, CancellationToken.None);
        await model2.StartAsync(noProgress, CancellationToken.None);

        var r1 = model1.GetResult();
        var r2 = model2.GetResult();

        Assert.Equal(r1.FinalMeanOpinion, r2.FinalMeanOpinion);
        Assert.Equal(r1.ClusterCount, r2.ClusterCount);
        Assert.Equal(r1.FinalOpinions.Count, r2.FinalOpinions.Count);

        for (int i = 0; i < r1.FinalOpinions.Count; i++)
            Assert.Equal(r1.FinalOpinions[i], r2.FinalOpinions[i]);
    }

    [Fact]
    public async Task DifferentSeeds_ProduceDifferentResults()
    {
        var model1 = new DiscreteOpinionModel();
        var model2 = new DiscreteOpinionModel();
        model1.Configure(DefaultConfig(seed: 1));
        model2.Configure(DefaultConfig(seed: 2));

        var noProgress = new Progress<SimulationProgress>(_ => { });
        await model1.StartAsync(noProgress, CancellationToken.None);
        await model2.StartAsync(noProgress, CancellationToken.None);

        // With different seeds the final mean opinions should differ
        // (not guaranteed but overwhelmingly likely with any realistic run)
        var r1 = model1.GetResult();
        var r2 = model2.GetResult();
        Assert.NotEqual(r1.FinalMeanOpinion, r2.FinalMeanOpinion);
    }

    [Fact]
    public async Task AllOpinions_StayInBounds()
    {
        var model = new DiscreteOpinionModel();
        model.Configure(DefaultConfig());
        var noProgress = new Progress<SimulationProgress>(_ => { });
        await model.StartAsync(noProgress, CancellationToken.None);

        var result = model.GetResult();
        foreach (var op in result.FinalOpinions)
        {
            Assert.InRange(op, 0.0, 1.0);
        }
    }

    [Fact]
    public async Task HighThreshold_ConvergesToFewClusters()
    {
        var config = DefaultConfig();
        config.PopulationSize = 100;
        config.Steps = 5000;
        config.ConfidenceThreshold = 0.5; // very open-minded agents
        config.ClusterTolerance = 0.05;

        var model = new DiscreteOpinionModel();
        model.Configure(config);
        var noProgress = new Progress<SimulationProgress>(_ => { });
        await model.StartAsync(noProgress, CancellationToken.None);

        var result = model.GetResult();
        // With high threshold, should converge to 1–2 clusters
        Assert.InRange(result.ClusterCount, 1, 3);
    }

    [Fact]
    public async Task Influencer_PullsOpinionTowardTarget()
    {
        var config = DefaultConfig();
        config.PopulationSize = 50;
        config.Steps = 2000;
        config.InfluencerCount = 1;
        config.InfluencerTarget = 0.9;
        config.InfluencerThreshold = 0.8;
        config.InfluencerStrength = 0.5;
        config.ConfidenceThreshold = 0.0; // ordinary agents don't interact with each other

        var model = new DiscreteOpinionModel();
        model.Configure(config);
        var noProgress = new Progress<SimulationProgress>(_ => { });
        await model.StartAsync(noProgress, CancellationToken.None);

        var result = model.GetResult();
        // Mean opinion should be pulled toward 0.9
        Assert.True(result.FinalMeanOpinion > 0.5,
            $"Expected mean > 0.5 but got {result.FinalMeanOpinion:F4}");
    }

    [Fact]
    public async Task CancellationToken_StopsRun()
    {
        var config = DefaultConfig();
        config.Steps = 10_000_000; // very long run

        var model = new DiscreteOpinionModel();
        model.Configure(config);

        using var cts = new CancellationTokenSource();
        cts.CancelAfter(TimeSpan.FromMilliseconds(200));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => model.StartAsync(new Progress<SimulationProgress>(_ => { }), cts.Token));
    }
}
