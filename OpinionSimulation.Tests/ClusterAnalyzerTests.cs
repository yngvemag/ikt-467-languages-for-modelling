using Xunit;
using OpinionSimulation.Models;
using OpinionSimulation.Simulation;

namespace OpinionSimulation.Tests;

public sealed class ClusterAnalyzerTests
{
    [Fact]
    public void EmptyPopulation_ReturnsNoClusters()
    {
        var result = ClusterAnalyzer.Analyze([], tolerance: 0.05);
        Assert.Empty(result);
    }

    [Fact]
    public void SingleAgent_ReturnsOneCluster()
    {
        var agents = new[] { new Agent { Id = 0, Opinion = 0.5 } };
        var result = ClusterAnalyzer.Analyze(agents, tolerance: 0.05);
        Assert.Single(result);
        Assert.Equal(0.5, result[0].Center);
        Assert.Equal(1, result[0].Size);
    }

    [Fact]
    public void TightGroup_ReturnsOneCluster()
    {
        var agents = new[]
        {
            new Agent { Id = 0, Opinion = 0.49 },
            new Agent { Id = 1, Opinion = 0.50 },
            new Agent { Id = 2, Opinion = 0.51 }
        };
        var result = ClusterAnalyzer.Analyze(agents, tolerance: 0.05);
        Assert.Single(result);
        Assert.Equal(3, result[0].Size);
        Assert.InRange(result[0].Center, 0.49, 0.51);
    }

    [Fact]
    public void TwoDistinctGroups_ReturnsTwoClusters()
    {
        var agents = new[]
        {
            new Agent { Id = 0, Opinion = 0.10 },
            new Agent { Id = 1, Opinion = 0.11 },
            new Agent { Id = 2, Opinion = 0.90 },
            new Agent { Id = 3, Opinion = 0.91 }
        };
        var result = ClusterAnalyzer.Analyze(agents, tolerance: 0.05);
        Assert.Equal(2, result.Count);
        Assert.Equal(2, result[0].Size);
        Assert.Equal(2, result[1].Size);
    }

    [Fact]
    public void ExactToleranceBoundary_IsStrictlyGreaterThan()
    {
        // Gap exactly equal to tolerance should NOT split the cluster
        var agents = new[]
        {
            new Agent { Id = 0, Opinion = 0.0 },
            new Agent { Id = 1, Opinion = 0.05 }  // gap == tolerance
        };
        // Gap of 0.05 is NOT > 0.05, so stays in one cluster
        var result = ClusterAnalyzer.Analyze(agents, tolerance: 0.05);
        Assert.Single(result);
    }
}
