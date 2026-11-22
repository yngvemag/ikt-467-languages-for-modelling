namespace OpinionSimulation.Models;

public sealed record RunResult(
    int TotalSteps,
    double FinalMeanOpinion,
    int ClusterCount,
    IReadOnlyList<OpinionCluster> Clusters,
    int InfluencedCount,
    IReadOnlyList<double> FinalOpinions,
    IReadOnlyList<(int Step, double MeanOpinion)> OpinionTimeSeries,
    TimeSpan Duration
);

public sealed record OpinionCluster(double Center, int Size);
