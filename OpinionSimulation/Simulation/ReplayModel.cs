using OpinionSimulation.Models;

namespace OpinionSimulation.Simulation;

/// <summary>
/// Replays a pre-recorded encounter sequence step by step.
/// Implements ISteppable so it plugs into the same step-mode UI as DiscreteOpinionModel.
/// The agent pair for each step is fixed by the original recording; the watchedAgentId
/// parameter in PrepareStepAsync is ignored.
/// </summary>
public sealed class ReplayModel : ISteppable
{
    private readonly IReadOnlyList<AgentState> _initialStates;
    private readonly IReadOnlyList<Encounter> _encounters;
    private readonly Dictionary<int, (double Opinion, bool IsInfluencer)> _agents;
    private readonly Stack<(int Step, Encounter? Last)> _stepHistory = new();
    private int _currentStep;
    private Encounter? _lastEncounter;
    private Encounter? _pendingEncounter;

    public ReplayModel(IReadOnlyList<AgentState> initialStates, IReadOnlyList<Encounter> encounters)
    {
        _initialStates = initialStates;
        _encounters = encounters;
        _agents = initialStates.ToDictionary(s => s.AgentId, s => (s.Opinion, s.IsInfluencer));
        _currentStep = 0;
    }

    public int CurrentStep => _currentStep;
    public int TotalSteps => _encounters.Count;
    public bool IsComplete => _currentStep >= _encounters.Count;
    public Encounter? LastEncounter => _lastEncounter;
    public bool CanStepBack => _stepHistory.Count > 0;
    public bool HasPendingMeeting => _pendingEncounter is not null;
    public Encounter? PreviewedEncounter => _pendingEncounter;

    public IReadOnlyList<AgentState> CurrentAgentStates =>
        _agents.Select(kv => new AgentState(kv.Key, kv.Value.Opinion, kv.Value.IsInfluencer))
               .OrderBy(s => s.AgentId)
               .ToList();

    /// <summary>
    /// Loads the next encounter involving the watched agent as the preview.
    /// All encounters before it are applied silently so agent opinions stay consistent.
    /// If no watched agent is selected, the very next encounter is used.
    /// </summary>
    public Task PrepareStepAsync(int? watchedAgentId = null)
    {
        if (IsComplete || _pendingEncounter is not null) return Task.CompletedTask;

        if (watchedAgentId.HasValue)
        {
            // Fast-forward through encounters that don't involve the watched agent.
            while (_currentStep < _encounters.Count)
            {
                var enc = _encounters[_currentStep];
                if (enc.AgentAId == watchedAgentId.Value || enc.AgentBId == watchedAgentId.Value)
                {
                    _pendingEncounter = enc;
                    break;
                }
                // Apply silently — keep opinion state consistent without showing this encounter.
                if (_agents.TryGetValue(enc.AgentAId, out var sa))
                    _agents[enc.AgentAId] = (enc.OpinionAAfter, sa.IsInfluencer);
                if (_agents.TryGetValue(enc.AgentBId, out var sb))
                    _agents[enc.AgentBId] = (enc.OpinionBAfter, sb.IsInfluencer);
                _currentStep++;
            }
            // If we exhausted the list without finding a match, IsComplete is now true.
        }
        else
        {
            _pendingEncounter = _encounters[_currentStep];
        }

        return Task.CompletedTask;
    }

    public Task CommitMeetingAsync()
    {
        if (_pendingEncounter is null) return Task.CompletedTask;

        _stepHistory.Push((_currentStep, _lastEncounter));

        var enc = _pendingEncounter;
        if (_agents.TryGetValue(enc.AgentAId, out var sa))
            _agents[enc.AgentAId] = (enc.OpinionAAfter, sa.IsInfluencer);
        if (_agents.TryGetValue(enc.AgentBId, out var sb))
            _agents[enc.AgentBId] = (enc.OpinionBAfter, sb.IsInfluencer);

        _currentStep++;
        _lastEncounter = new Encounter(
            _currentStep,
            enc.AgentAId, enc.AgentBId,
            enc.OpinionABefore, enc.OpinionBBefore,
            enc.OpinionAAfter,  enc.OpinionBAfter,
            enc.Interacted);
        _pendingEncounter = null;
        return Task.CompletedTask;
    }

    /// <summary>Resets to step 0 and restores initial agent opinions so the replay can be restarted.</summary>
    public void InitStep()
    {
        _currentStep = 0;
        _lastEncounter = null;
        _pendingEncounter = null;
        _stepHistory.Clear();
        foreach (var s in _initialStates)
            _agents[s.AgentId] = (s.Opinion, s.IsInfluencer);
    }

    public Task StepBackAsync()
    {
        if (_stepHistory.Count == 0) return Task.CompletedTask;
        var (targetStep, previousLast) = _stepHistory.Pop();

        // Reset to initial opinions
        foreach (var s in _initialStates)
            _agents[s.AgentId] = (s.Opinion, s.IsInfluencer);

        // Re-apply encounters 0..targetStep-1 from the original recording
        for (int i = 0; i < targetStep; i++)
        {
            var enc = _encounters[i];
            if (_agents.TryGetValue(enc.AgentAId, out var sa))
                _agents[enc.AgentAId] = (enc.OpinionAAfter, sa.IsInfluencer);
            if (_agents.TryGetValue(enc.AgentBId, out var sb))
                _agents[enc.AgentBId] = (enc.OpinionBAfter, sb.IsInfluencer);
        }

        _currentStep = targetStep;
        _pendingEncounter = null;
        _lastEncounter = previousLast;
        return Task.CompletedTask;
    }

    public Task SeekToStepAsync(int targetStep)
    {
        targetStep = Math.Clamp(targetStep, 0, _encounters.Count);

        foreach (var s in _initialStates)
            _agents[s.AgentId] = (s.Opinion, s.IsInfluencer);

        for (int i = 0; i < targetStep; i++)
        {
            var enc = _encounters[i];
            if (_agents.TryGetValue(enc.AgentAId, out var sa))
                _agents[enc.AgentAId] = (enc.OpinionAAfter, sa.IsInfluencer);
            if (_agents.TryGetValue(enc.AgentBId, out var sb))
                _agents[enc.AgentBId] = (enc.OpinionBAfter, sb.IsInfluencer);
        }

        _currentStep = targetStep;
        _pendingEncounter = null;
        _lastEncounter = targetStep > 0 ? _encounters[targetStep - 1] : null;
        _stepHistory.Clear();
        return Task.CompletedTask;
    }

    public async Task StepOnceAsync()
    {
        await PrepareStepAsync(null);
        await CommitMeetingAsync();
    }
}
