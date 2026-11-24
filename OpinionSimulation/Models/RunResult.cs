namespace OpinionSimulation.Models;

public sealed record RunResult(
    int TotalSteps,
    double FinalMeanOpinion,
    int ClusterCount,
    IReadOnlyList<OpinionCluster> Clusters,
    int InfluencedCount,
    IReadOnlyList<double> FinalOpinions,
    IReadOnlyList<TimePoint> OpinionTimeSeries,
    TimeSpan Duration,
    IReadOnlyList<RecordedState> Snapshots);

public sealed record OpinionCluster(double Center, int Size);
public sealed record TimePoint(int Step, double MeanOpinion);
