using OpinionSimulation.Logging;
using OpinionSimulation.Models;

namespace OpinionSimulation.Simulation;

public sealed class DiscreteOpinionModel : IModelRun, ISteppable
{
    public string ModelName => "Discrete (Bounded Confidence + Influencer)";
    public TimeMode TimeMode => TimeMode.Discrete;

    private ExperimentConfiguration _config = null!;
    private Population _population = null!;
    private readonly List<RecordedState> _snapshots = [];
    private readonly List<Encounter> _encounters = [];
    private List<AgentState> _initialStates = [];
    private readonly Stack<(int Step, Encounter? Last)> _stepHistory = new();
    private RunResult? _result;
    private DateTime _startedAt;
    private CancellationTokenSource? _stopCts;

    // Lifted for ISteppable sharing with StartAsync
    private Random _rng = null!;
    private int _currentStep;
    private Encounter? _lastEncounter;

    // Pending sub-step state (Prepare phase)
    private Agent? _pendingA;
    private Agent? _pendingB;
    private (double NewA, double NewB, bool Interacted)? _pendingOutcome;

    // ── ISteppable ───────────────────────────────────────────
    public int CurrentStep => _currentStep;
    public int TotalSteps => _config?.Steps ?? 0;
    public bool IsComplete => _currentStep >= (_config?.Steps ?? 0);

    public IReadOnlyList<AgentState> CurrentAgentStates =>
        _population?.Agents.Select(a => new AgentState(a.Id, a.Opinion, a.IsInfluencer)).ToList()
        ?? [];

    public Encounter? LastEncounter => _lastEncounter;
    public bool CanStepBack => _stepHistory.Count > 0;

    public bool HasPendingMeeting => _pendingA is not null;

    /// Encounter with the before-opinions as OpinionXBefore and
    /// the computed (not-yet-applied) outcomes as OpinionXAfter.
    public Encounter? PreviewedEncounter =>
        _pendingA is not null && _pendingB is not null && _pendingOutcome.HasValue
            ? new Encounter(
                _currentStep + 1,
                _pendingA.Id, _pendingB.Id,
                _pendingA.Opinion, _pendingB.Opinion,
                _pendingOutcome.Value.NewA, _pendingOutcome.Value.NewB,
                _pendingOutcome.Value.Interacted)
            : null;

    public void InitStep()
    {
        _currentStep = 0;
        _lastEncounter = null;
        _result = null;
        _pendingA = null;
        _pendingB = null;
        _pendingOutcome = null;
        _snapshots.Clear();
        _encounters.Clear();
        _stepHistory.Clear();
        _startedAt = DateTime.UtcNow;
    }

    /// Phase 1: selects two agents and calculates the meeting outcome,
    /// but does NOT change any opinions yet.
    /// When <paramref name="watchedAgentId"/> is provided the watched agent is
    /// always one of the two participants.
    public Task PrepareStepAsync(int? watchedAgentId = null)
    {
        if (IsComplete || _pendingA is not null) return Task.CompletedTask;

        var agents = _population.Agents;
        int n = agents.Count;

        if (_config.ScriptedPairA.HasValue && _config.ScriptedPairB.HasValue)
        {
            _pendingA = agents[_config.ScriptedPairA.Value];
            _pendingB = agents[_config.ScriptedPairB.Value];
            _pendingOutcome = ComputeMeetingOutcome(_pendingA, _pendingB);
            return Task.CompletedTask;
        }

        if (watchedAgentId.HasValue)
        {
            int wi = agents.FindIndex(a => a.Id == watchedAgentId.Value);
            if (wi >= 0)
            {
                int j;
                do { j = _rng.Next(n); } while (j == wi);
                _pendingA = agents[wi];
                _pendingB = agents[j];
                _pendingOutcome = ComputeMeetingOutcome(_pendingA, _pendingB);
                return Task.CompletedTask;
            }
        }

        int i = _rng.Next(n);
        int k;
        do { k = _rng.Next(n); } while (k == i);
        _pendingA = agents[i];
        _pendingB = agents[k];
        _pendingOutcome = ComputeMeetingOutcome(_pendingA, _pendingB);
        return Task.CompletedTask;
    }

    /// Phase 2: applies the outcome prepared by PrepareStepAsync and advances the step counter.
    public Task CommitMeetingAsync()
    {
        if (_pendingA is null || _pendingB is null || !_pendingOutcome.HasValue)
            return Task.CompletedTask;

        _stepHistory.Push((_currentStep, _lastEncounter));

        _currentStep++;
        var (newA, newB, interacted) = _pendingOutcome.Value;
        double opA = _pendingA.Opinion;
        double opB = _pendingB.Opinion;

        _pendingA.Opinion = newA;
        _pendingB.Opinion = newB;

        _lastEncounter = new Encounter(_currentStep, _pendingA.Id, _pendingB.Id, opA, opB, newA, newB, interacted);

        // Always record in step mode so StepBackAsync can re-apply the history.
        _encounters.Add(_lastEncounter);

        _pendingA = null;
        _pendingB = null;
        _pendingOutcome = null;

        if (_config.RecordSnapshots && _currentStep % _config.SnapshotInterval == 0)
            _snapshots.Add(TakeSnapshot(_currentStep));

        if (_currentStep >= _config.Steps)
            _result = BuildResult();

        return Task.CompletedTask;
    }

    /// Convenience: Prepare + Commit in one call (used by the full-run loop and StepOnceAsync).
    public async Task StepOnceAsync()
    {
        await PrepareStepAsync(null);
        await CommitMeetingAsync();
    }

    public Task StepBackAsync()
    {
        if (_stepHistory.Count == 0) return Task.CompletedTask;
        var (targetStep, previousLast) = _stepHistory.Pop();

        // Reset all agent opinions to initial
        var agentById = _population.Agents.ToDictionary(a => a.Id);
        foreach (var s in _initialStates)
            agentById[s.AgentId].Opinion = s.Opinion;

        // Re-apply the first targetStep encounters
        for (int i = 0; i < targetStep; i++)
        {
            agentById[_encounters[i].AgentAId].Opinion = _encounters[i].OpinionAAfter;
            agentById[_encounters[i].AgentBId].Opinion = _encounters[i].OpinionBAfter;
        }

        // Discard encounters that are now in the future so the list stays consistent
        while (_encounters.Count > targetStep)
            _encounters.RemoveAt(_encounters.Count - 1);

        _currentStep = targetStep;
        _pendingA = null;
        _pendingB = null;
        _pendingOutcome = null;
        _lastEncounter = previousLast;
        _result = null;
        return Task.CompletedTask;
    }

    public Task SeekToStepAsync(int targetStep)
    {
        targetStep = Math.Clamp(targetStep, 0, _encounters.Count);

        var agentById = _population.Agents.ToDictionary(a => a.Id);
        foreach (var s in _initialStates)
            agentById[s.AgentId].Opinion = s.Opinion;

        for (int i = 0; i < targetStep; i++)
        {
            agentById[_encounters[i].AgentAId].Opinion = _encounters[i].OpinionAAfter;
            agentById[_encounters[i].AgentBId].Opinion = _encounters[i].OpinionBAfter;
        }

        while (_encounters.Count > targetStep)
            _encounters.RemoveAt(_encounters.Count - 1);

        _currentStep = targetStep;
        _pendingA = null;
        _pendingB = null;
        _pendingOutcome = null;
        _lastEncounter = targetStep > 0 ? _encounters[targetStep - 1] : null;
        _result = null;
        _stepHistory.Clear();
        return Task.CompletedTask;
    }

    /// Computes what the meeting outcome would be without modifying any agent.
    private (double NewA, double NewB, bool Interacted) ComputeMeetingOutcome(Agent a, Agent b)
    {
        double opA = a.Opinion, opB = b.Opinion;
        double newA = opA, newB = opB;
        bool interacted = false;

        if (!a.IsInfluencer && !b.IsInfluencer)
        {
            if (Math.Abs(opA - opB) < _config.ConfidenceThreshold)
            {
                // Susceptibility scales each agent's step size (doc 03/05 formula)
                newA = Clamp(opA + _config.ConvergenceRate * a.Susceptibility * (opB - opA));
                newB = Clamp(opB + _config.ConvergenceRate * b.Susceptibility * (opA - opB));
                interacted = true;
            }
        }
        else
        {
            var (influencer, ordinary) = a.IsInfluencer
                ? ((InfluencerAgent)a, b)
                : ((InfluencerAgent)b, a);

            double opInf = influencer.Opinion;
            double opOrd = ordinary.Opinion;

            if (Math.Abs(opInf - opOrd) < influencer.InfluencerThreshold)
            {
                double newOrd = Clamp(opOrd + influencer.InfluencerStrength   * (opInf - opOrd));
                double newInf = Clamp(opInf + influencer.InfluencerResistance * (opOrd - opInf));
                if (a.IsInfluencer) { newA = newInf; newB = newOrd; }
                else                { newA = newOrd; newB = newInf; }
                interacted = true;
            }
        }

        return (newA, newB, interacted);
    }

    // ── IModelRun ────────────────────────────────────────────
    public void Configure(ExperimentConfiguration config)
    {
        _config = config;
        _population = BuildPopulation(config);
        _rng = config.Seed.HasValue ? new Random(config.Seed.Value) : new Random();
        _currentStep = 0;
        _lastEncounter = null;
        _snapshots.Clear();
        _encounters.Clear();
        _result = null;
        // Capture agent opinions before any encounters for replay support
        _initialStates = _population.Agents
            .Select(a => new AgentState(a.Id, a.Opinion, a.IsInfluencer))
            .ToList();
    }

    public async Task StartAsync(IProgress<SimulationProgress> progress, CancellationToken ct)
    {
        _startedAt = DateTime.UtcNow;
        _stopCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = _stopCts.Token;

        // Cap UI progress reports to ~100 regardless of step count or snapshot interval.
        // Yielding every 500 steps is kept separately so cancellation stays responsive.
        int reportEvery = Math.Max(500, _config.Steps / 100);

        for (int step = 1; step <= _config.Steps; step++)
        {
            token.ThrowIfCancellationRequested();

            _currentStep = step;
            DoOneStep(step);

            if (_config.RecordForReplay)
                _encounters.Add(_lastEncounter!);

            if (_config.RecordSnapshots && step % _config.SnapshotInterval == 0)
                _snapshots.Add(TakeSnapshot(step));

            if (step % reportEvery == 0)
            {
                var ops = _population.Agents.Select(a => a.Opinion).ToList();
                progress.Report(new SimulationProgress(step, _config.Steps, ops.Average(), 0, ops));
            }

            // Yield every 500 steps for cancellation responsiveness and UI thread cooperation
            if (step % 500 == 0)
                await Task.Yield();
        }

        _result = BuildResult();
    }

    public Task StopAsync()
    {
        _stopCts?.Cancel();
        return Task.CompletedTask;
    }

    public void Log(IRunLogger logger)
    {
        foreach (var snapshot in _snapshots)
            logger.LogStep(snapshot.Step, snapshot);

        foreach (var encounter in _encounters)
            logger.LogEncounter(encounter);

        if (_result is not null)
            logger.LogRunEnd(_result);
    }

    public RunResult GetResult()
    {
        return _result ?? throw new InvalidOperationException("Run has not completed.");
    }

    // ── Core simulation step ─────────────────────────────────
    private void DoOneStep(int step)
    {
        var agents = _population.Agents;
        int n = agents.Count;

        Agent a, b;
        if (_config.ScriptedPairA.HasValue && _config.ScriptedPairB.HasValue)
        {
            a = agents[_config.ScriptedPairA.Value];
            b = agents[_config.ScriptedPairB.Value];
        }
        else
        {
            int i = _rng.Next(n);
            int j;
            do { j = _rng.Next(n); } while (j == i);
            a = agents[i];
            b = agents[j];
        }

        var opA = a.Opinion;
        var opB = b.Opinion;

        bool interacted = false;

        if (!a.IsInfluencer && !b.IsInfluencer)
        {
            // Ordinary pair — Deffuant rule (susceptibility scales each agent's step size)
            if (Math.Abs(opA - opB) < _config.ConfidenceThreshold)
            {
                a.Opinion = Clamp(opA + _config.ConvergenceRate * a.Susceptibility * (opB - opA));
                b.Opinion = Clamp(opB + _config.ConvergenceRate * b.Susceptibility * (opA - opB));
                interacted = true;
            }
        }
        else
        {
            // At least one influencer
            var (influencer, ordinary) = a.IsInfluencer
                ? ((InfluencerAgent)a, b)
                : ((InfluencerAgent)b, a);

            double opInf = influencer.Opinion;
            double opOrd = ordinary.Opinion;
            double diff = Math.Abs(opInf - opOrd);

            if (diff < influencer.InfluencerThreshold)
            {
                ordinary.Opinion   = Clamp(opOrd + influencer.InfluencerStrength   * (opInf - opOrd));
                influencer.Opinion = Clamp(opInf + influencer.InfluencerResistance * (opOrd - opInf));
                interacted = true;
            }
        }

        _lastEncounter = new Encounter(step, a.Id, b.Id, opA, opB, a.Opinion, b.Opinion, interacted);
    }

    // ── Snapshot / result helpers ────────────────────────────
    private RecordedState TakeSnapshot(int step)
    {
        var agentStates = _population.Agents
            .Select(a => new AgentState(a.Id, a.Opinion, a.IsInfluencer))
            .ToList();

        double mean = agentStates.Average(s => s.Opinion);
        var clusters = ClusterAnalyzer.Analyze(_population.Agents, _config.ClusterTolerance);

        return new RecordedState(step, mean, clusters.Count, agentStates);
    }

    private RunResult BuildResult()
    {
        var agents = _population.Agents;
        double mean = agents.Average(a => a.Opinion);
        var clusters = ClusterAnalyzer.Analyze(agents, _config.ClusterTolerance);

        int influenced = agents
            .Where(a => !a.IsInfluencer)
            .Count(a => Math.Abs(a.Opinion - _config.InfluencerTarget) < _config.InfluencedSuccessTolerance);

        var finalOpinions = agents.Select(a => a.Opinion).ToList();

        var timeSeries = _snapshots
            .Select(s => new TimePoint(s.Step, s.MeanOpinion))
            .ToList();

        return new RunResult(
            _config.Steps,
            mean,
            clusters.Count,
            clusters,
            influenced,
            finalOpinions,
            timeSeries,
            DateTime.UtcNow - _startedAt,
            _snapshots,
            _config.RecordForReplay ? (IReadOnlyList<AgentState>)_initialStates : null,
            _config.RecordForReplay ? (IReadOnlyList<Encounter>)_encounters : null);
    }

    private static Population BuildPopulation(ExperimentConfiguration config)
    {
        var rng = config.Seed.HasValue ? new Random(config.Seed.Value) : new Random();
        var pop = new Population();

        // Ordinary agents
        for (int i = 0; i < config.PopulationSize - config.InfluencerCount; i++)
        {
            pop.Agents.Add(new Agent
            {
                Id = i,
                Opinion = (config.InitialOpinions != null && i < config.InitialOpinions.Count)
                    ? config.InitialOpinions[i]
                    : rng.NextDouble(),
                Susceptibility = 1.0
            });
        }

        // Influencer agents — start at target opinion; drift toward interacting agents
        // only if InfluencerResistance > 0.
        for (int i = 0; i < config.InfluencerCount; i++)
        {
            pop.Agents.Add(new InfluencerAgent
            {
                Id = config.PopulationSize - config.InfluencerCount + i,
                Opinion = config.InfluencerTarget,
                Susceptibility = 0.0,
                InfluencerThreshold  = config.InfluencerThreshold,
                InfluencerStrength   = config.InfluencerStrength,
                InfluencerResistance = config.InfluencerResistance
            });
        }

        return pop;
    }

    private static double Clamp(double value) =>
        value < 0.0 ? 0.0 : value > 1.0 ? 1.0 : value;
}
