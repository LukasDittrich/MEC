using AlgorithmenLib.Compatibility;

namespace AmpelLib;

/// <summary>Zentrale, WPF-unabhängige Ampelsteuerung.</summary>
public sealed class AmpelController : IAsyncDisposable
{
    private readonly object _sync = new();
    private readonly AmpelTiming _timing;
    private readonly CompatibilityList<AmpelSignal> _compatibility = AmpelCompatibility.Create();
    private readonly List<AmpelSignal> _requests = new();
    private readonly Dictionary<AmpelSignal, AmpelState> _states =
        Enum.GetValues<AmpelSignal>().ToDictionary(x => x, _ => AmpelState.Rot);
    private CancellationTokenSource? _cts;
    private Task? _worker;
    private AmpelOperationMode _mode = AmpelOperationMode.Aus;
    private AmpelPhase _phase = AmpelPhase.Aus;
    private AmpelSignal[] _activeGroup = Array.Empty<AmpelSignal>();
    private DateTimeOffset _phaseEndsAt, _nextBlinkAt;
    private bool _blinkOn;
    private int _serviceIndex;

    public event EventHandler<AmpelSnapshot>? StateChanged;

    public AmpelController(AmpelTiming? timing = null)
    {
        _timing = timing ?? new AmpelTiming();
        _timing.Validate();
    }

    public AmpelSnapshot Snapshot { get { lock (_sync) return CreateSnapshot(); } }
    public bool IsRunning { get { lock (_sync) return _worker is { IsCompleted: false }; } }

    public void SetOperationMode(AmpelOperationMode mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        AmpelSnapshot snapshot;
        lock (_sync)
        {
            _mode = mode;
            _requests.Clear();
            _activeGroup = Array.Empty<AmpelSignal>();
            _phase = mode == AmpelOperationMode.Aus ? AmpelPhase.Aus : AmpelPhase.Grundstellung;
            SetAll(mode == AmpelOperationMode.Aus ? AmpelState.Aus : AmpelState.Rot);
            _phaseEndsAt = DateTimeOffset.UtcNow;
            _nextBlinkAt = DateTimeOffset.UtcNow;
            _blinkOn = false;
            _serviceIndex = 0;
            snapshot = CreateSnapshot();
        }
        Publish(snapshot);
    }

    public void Request(AmpelSignal signal)
    {
        if (!Enum.IsDefined(signal)) throw new ArgumentOutOfRangeException(nameof(signal));
        AmpelSnapshot snapshot;
        lock (_sync)
        {
            if (!_requests.Contains(signal)) _requests.Add(signal);
            snapshot = CreateSnapshot();
        }
        Publish(snapshot);
    }

    public bool CancelRequest(AmpelSignal signal)
    {
        AmpelSnapshot snapshot;
        bool removed;
        lock (_sync) { removed = _requests.Remove(signal); snapshot = CreateSnapshot(); }
        if (removed) Publish(snapshot);
        return removed;
    }

    public void ClearRequests()
    {
        AmpelSnapshot snapshot;
        lock (_sync) { _requests.Clear(); snapshot = CreateSnapshot(); }
        Publish(snapshot);
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            if (_worker is { IsCompleted: false }) return Task.CompletedTask;
            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _worker = RunAsync(_cts.Token);
        }
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        Task? worker;
        lock (_sync) { _cts?.Cancel(); worker = _worker; }
        if (worker is not null)
        {
            try { await worker.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        AmpelSnapshot snapshot;
        lock (_sync)
        {
            SetAll(AmpelState.Aus);
            _mode = AmpelOperationMode.Aus;
            _phase = AmpelPhase.Aus;
            _activeGroup = Array.Empty<AmpelSignal>();
            snapshot = CreateSnapshot();
            _cts?.Dispose(); _cts = null; _worker = null;
        }
        Publish(snapshot);
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(_timing.TickInterval);
        while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
        {
            AmpelSnapshot? changed;
            lock (_sync) changed = Advance(DateTimeOffset.UtcNow);
            if (changed is not null) Publish(changed);
        }
    }

    private AmpelSnapshot? Advance(DateTimeOffset now)
    {
        switch (_mode)
        {
            case AmpelOperationMode.Aus: return null;
            case AmpelOperationMode.Standby:
                if (now < _nextBlinkAt) return null;
                _blinkOn = !_blinkOn;
                SetAll(AmpelState.Rot);
                foreach (var signal in Enum.GetValues<AmpelSignal>())
                    if ((int)signal / 100 == 2 && (int)signal % 10 != 3)
                        _states[signal] = _blinkOn ? AmpelState.Gelb : AmpelState.Aus;
                _phase = AmpelPhase.StandbyBlinken;
                _nextBlinkAt = now + _timing.StandbyBlinkInterval;
                return CreateSnapshot();
            case AmpelOperationMode.Service:
                if (now < _phaseEndsAt) return null;
                var all = Enum.GetValues<AmpelSignal>();
                SetAll(AmpelState.Rot);
                _states[all[_serviceIndex++ % all.Length]] = AmpelState.Gruen;
                _phase = AmpelPhase.Service;
                _phaseEndsAt = now + _timing.ServiceStep;
                return CreateSnapshot();
            case AmpelOperationMode.Intervall:
            case AmpelOperationMode.Abfrage:
                return AdvanceNormal(now);
            default: return null;
        }
    }

    private AmpelSnapshot? AdvanceNormal(DateTimeOffset now)
    {
        if (_phase == AmpelPhase.Grundstellung)
        {
            if (now < _phaseEndsAt) return null;
            if (_mode == AmpelOperationMode.Intervall && _requests.Count == 0)
                _requests.AddRange(new[] { AmpelSignal.Ampel1_11, AmpelSignal.Ampel1_21 });
            if (_requests.Count == 0)
            {
                SetAll(AmpelState.Rot);
                _phaseEndsAt = now + _timing.TickInterval;
                return null;
            }

            var selection = CompatibleGroupSelector.SelectBestGroup(_requests, _compatibility);
            _activeGroup = selection.Group.ToArray();
            SetAll(AmpelState.Rot);
            foreach (var signal in _activeGroup) _states[signal] = AmpelState.RotGelb;
            _phase = AmpelPhase.RotGelb;
            _phaseEndsAt = now + _timing.RedYellow;
            return CreateSnapshot();
        }

        if (now < _phaseEndsAt) return null;
        switch (_phase)
        {
            case AmpelPhase.RotGelb:
                SetAll(AmpelState.Rot);
                foreach (var signal in _activeGroup) _states[signal] = AmpelState.Gruen;
                _phase = AmpelPhase.Gruen; _phaseEndsAt = now + _timing.Green;
                break;
            case AmpelPhase.Gruen:
                foreach (var signal in _activeGroup) _states[signal] = AmpelState.Gelb;
                _phase = AmpelPhase.Gelb; _phaseEndsAt = now + _timing.Yellow;
                break;
            case AmpelPhase.Gelb:
                SetAll(AmpelState.Rot);
                foreach (var signal in _activeGroup) _requests.Remove(signal);
                _activeGroup = Array.Empty<AmpelSignal>();
                _phase = AmpelPhase.Grundstellung; _phaseEndsAt = now + _timing.AllRed;
                break;
        }
        return CreateSnapshot();
    }

    private void SetAll(AmpelState state)
    {
        foreach (var key in _states.Keys.ToArray()) _states[key] = state;
    }

    private AmpelSnapshot CreateSnapshot() => new()
    {
        Timestamp = DateTimeOffset.Now,
        OperationMode = _mode,
        Phase = _phase,
        Signals = new Dictionary<AmpelSignal, AmpelState>(_states),
        ActiveGroup = _activeGroup.ToArray(),
        PendingRequests = _requests.ToArray(),
        PhaseTimeRemaining = _phaseEndsAt > DateTimeOffset.UtcNow
            ? _phaseEndsAt - DateTimeOffset.UtcNow : TimeSpan.Zero
    };

    private void Publish(AmpelSnapshot snapshot) => StateChanged?.Invoke(this, snapshot);
    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);
}
