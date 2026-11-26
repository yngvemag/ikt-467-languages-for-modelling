using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

/// <summary>
/// Serializes/deserializes a list of RecordedState snapshots to/from compact binary.
///
/// Wire layout (little-endian):
///   Header (8 bytes):
///     [int32]  snapshotCount
///     [int32]  agentCount       — same for every snapshot
///   Per snapshot (16 + agentCount × 13 bytes):
///     [int32]   Step
///     [float64] MeanOpinion
///     [int32]   ClusterCount
///     per AgentState (13 bytes):
///       [int32]   AgentId
///       [float64] Opinion
///       [byte]    IsInfluencer (0 or 1)
/// </summary>
public static class SnapshotSerializer
{
    private const int HeaderBytes      = 8;
    private const int SnapshotOverhead = 16; // Step (4) + MeanOpinion (8) + ClusterCount (4)
    private const int AgentStateBytes  = 13; // AgentId (4) + Opinion (8) + IsInfluencer (1)

    public static byte[] Serialize(IReadOnlyList<RecordedState> snapshots)
    {
        int agentCount = snapshots.Count > 0 ? snapshots[0].AgentStates.Count : 0;
        int bytesPerSnapshot = SnapshotOverhead + agentCount * AgentStateBytes;
        var buffer = new byte[HeaderBytes + snapshots.Count * bytesPerSnapshot];

        using var ms = new MemoryStream(buffer);
        using var w = new BinaryWriter(ms);

        w.Write(snapshots.Count);
        w.Write(agentCount);

        foreach (var s in snapshots)
        {
            w.Write(s.Step);
            w.Write(s.MeanOpinion);
            w.Write(s.ClusterCount);
            foreach (var a in s.AgentStates)
            {
                w.Write(a.AgentId);
                w.Write(a.Opinion);
                w.Write(a.IsInfluencer);
            }
        }

        return buffer;
    }

    public static List<RecordedState> Deserialize(byte[] data)
    {
        using var ms = new MemoryStream(data, writable: false);
        using var r = new BinaryReader(ms);

        int snapshotCount = r.ReadInt32();
        int agentCount    = r.ReadInt32();

        var snapshots = new List<RecordedState>(snapshotCount);
        for (int i = 0; i < snapshotCount; i++)
        {
            int    step         = r.ReadInt32();
            double meanOpinion  = r.ReadDouble();
            int    clusterCount = r.ReadInt32();

            var agents = new AgentState[agentCount];
            for (int j = 0; j < agentCount; j++)
                agents[j] = new AgentState(r.ReadInt32(), r.ReadDouble(), r.ReadBoolean());

            snapshots.Add(new RecordedState(step, meanOpinion, clusterCount, agents));
        }

        return snapshots;
    }
}
