namespace OpinionSimulation.Models;

public sealed record RecordedState(
    int Step,
    double MeanOpinion,
    int ClusterCount,
    IReadOnlyList<AgentState> AgentStates
);

public sealed record AgentState(int AgentId, double Opinion, bool IsInfluencer);
