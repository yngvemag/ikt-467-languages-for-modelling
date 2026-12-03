namespace OpinionSimulation.Models;

public sealed class RunLogEntry
{
    public int Id { get; set; }
    public int ConfigurationId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public string LogFilePath { get; set; } = "";
    public string Status { get; set; } = "";
    public string? ResultJson { get; set; }
    public bool HasEncounters { get; set; }
}
