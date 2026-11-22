namespace OpinionSimulation.Models;

public class Agent
{
    public int Id { get; set; }
    public double Opinion { get; set; }
    public double Susceptibility { get; set; } = 1.0;
    public virtual bool IsInfluencer => false;
}
