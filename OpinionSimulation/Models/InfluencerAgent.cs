namespace OpinionSimulation.Models;

public sealed class InfluencerAgent : Agent
{
    public double InfluencerThreshold  { get; set; }
    public double InfluencerStrength   { get; set; }
    /// <summary>
    /// How much the influencer shifts toward the interacting agent (0 = fully fixed, 0.5 = max).
    /// Acts as the influencer's own convergence rate (mu).
    /// </summary>
    public double InfluencerResistance { get; set; }
    public override bool IsInfluencer => true;
}
