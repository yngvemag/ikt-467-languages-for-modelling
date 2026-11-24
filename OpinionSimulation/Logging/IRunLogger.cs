using OpinionSimulation.Models;

namespace OpinionSimulation.Logging;

public interface IRunLogger
{
    void BeginRun(string logFilePath, ExperimentConfiguration config);
    void LogStep(int step, RecordedState state);
    void LogEncounter(Encounter encounter);
    void LogRunEnd(RunResult result);
}
