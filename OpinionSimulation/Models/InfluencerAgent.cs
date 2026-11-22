namespace OpinionSimulation.Models;

public sealed class InfluencerAgent : Agent
{
    public double InfluencerThreshold { get; set; }
    public double InfluencerStrength { get; set; }
    public override bool IsInfluencer => true;
}
