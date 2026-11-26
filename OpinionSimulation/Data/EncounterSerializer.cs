using OpinionSimulation.Models;

namespace OpinionSimulation.Data;

/// <summary>
/// Serializes/deserializes a list of Encounter records to/from a compact binary format.
///
/// Wire layout (little-endian):
///   [int32]  count                     — number of encounters
///   per encounter (45 bytes each):
///     [int32]   Step
///     [int32]   AgentAId
///     [int32]   AgentBId
///     [float64] OpinionABefore
///     [float64] OpinionBBefore
///     [float64] OpinionAAfter
///     [float64] OpinionBAfter
///     [byte]    Interacted (0 or 1)
/// Total: 4 + N × 45 bytes
/// </summary>
public static class EncounterSerializer
{
    private const int BytesPerEncounter = 45; // 3×int + 4×double + 1×bool

    public static byte[] Serialize(IReadOnlyList<Encounter> encounters)
    {
        var buffer = new byte[4 + encounters.Count * BytesPerEncounter];
        using var ms = new MemoryStream(buffer);
        using var w = new BinaryWriter(ms);

        w.Write(encounters.Count);
        foreach (var e in encounters)
        {
            w.Write(e.Step);
            w.Write(e.AgentAId);
            w.Write(e.AgentBId);
            w.Write(e.OpinionABefore);
            w.Write(e.OpinionBBefore);
            w.Write(e.OpinionAAfter);
            w.Write(e.OpinionBAfter);
            w.Write(e.Interacted);
        }

        return buffer;
    }

    public static List<Encounter> Deserialize(byte[] data)
    {
        using var ms = new MemoryStream(data, writable: false);
        using var r = new BinaryReader(ms);

        var count = r.ReadInt32();
        var list = new List<Encounter>(count);
        for (int i = 0; i < count; i++)
        {
            list.Add(new Encounter(
                Step:            r.ReadInt32(),
                AgentAId:        r.ReadInt32(),
                AgentBId:        r.ReadInt32(),
                OpinionABefore:  r.ReadDouble(),
                OpinionBBefore:  r.ReadDouble(),
                OpinionAAfter:   r.ReadDouble(),
                OpinionBAfter:   r.ReadDouble(),
                Interacted:      r.ReadBoolean()));
        }
        return list;
    }
}
