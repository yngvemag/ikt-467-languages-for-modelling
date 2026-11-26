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
    IReadOnlyList<RecordedState> Snapshots,
    /// <summary>Agent opinions and influencer flags at step 0, before any encounters.
    /// Non-null only when the run was recorded with RecordForReplay = true.</summary>
    IReadOnlyList<AgentState>? InitialStates = null,
    /// <summary>Every encounter (interacted or not) in original order.
    /// Non-null only when the run was recorded with RecordForReplay = true.</summary>
    IReadOnlyList<Encounter>? Encounters = null);

public sealed record OpinionCluster(double Center, int Size);
public sealed record TimePoint(int Step, double MeanOpinion);
