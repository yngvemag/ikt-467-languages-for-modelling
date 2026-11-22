namespace OpinionSimulation.Models;

public sealed record Encounter(
    int Step,
    int AgentAId,
    int AgentBId,
    double OpinionABefore,
    double OpinionBBefore,
    double OpinionAAfter,
    double OpinionBAfter,
    bool Interacted
);
