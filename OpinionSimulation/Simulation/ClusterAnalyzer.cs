using OpinionSimulation.Models;

namespace OpinionSimulation.Simulation;

public static class ClusterAnalyzer
{
    public static IReadOnlyList<OpinionCluster> Analyze(IReadOnlyList<Agent> agents, double tolerance)
    {
        if (agents.Count == 0)
            return [];

        var sorted = agents.Select(a => a.Opinion).OrderBy(o => o).ToList();
        var clusters = new List<OpinionCluster>();
        var clusterOpinions = new List<double> { sorted[0] };

        for (int i = 1; i < sorted.Count; i++)
        {
            if (sorted[i] - sorted[i - 1] > tolerance)
            {
                clusters.Add(new OpinionCluster(clusterOpinions.Average(), clusterOpinions.Count));
                clusterOpinions = [];
            }
            clusterOpinions.Add(sorted[i]);
        }

        clusters.Add(new OpinionCluster(clusterOpinions.Average(), clusterOpinions.Count));
        return clusters;
    }
}
