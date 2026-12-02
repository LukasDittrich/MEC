using AlgorithmenLib.Compatibility;
using static AmpelLib.AmpelEnum;

namespace AmpelLib;

/// <summary>Zentrale, WPF-unabhängige Ampelsteuerung.</summary>
public sealed class AmpelController : IAsyncDisposable
{
    private readonly object _sync = new();
    private readonly AmpelTiming _timing;
    private readonly CompatibilityList<AmpelSignal> _compatibility = AmpelCompatibility.Create();
    private readonly List<AmpelRequest> _requests = new();
    private readonly List<AmpelEmergencyRequest> _emergencyRequests = new();
    private readonly Dictionary<AmpelSignal, AmpelStateEnum> _states =
        Enum.GetValues<AmpelSignal>().ToDictionary(x => x, _ => AmpelStateEnum.Rot);

    private CancellationTokenSource? _cts;
    private Task? _worker;
    private AmpelOperationMode _mode = AmpelOperationMode.Aus;
    private AmpelPhase _phase = AmpelPhase.Aus;
    private AmpelSignal[] _activeGroup = Array.Empty<AmpelSignal>();
    private AmpelRequest _currentRequest = AmpelRequest.Keine;
    private AmpelEmergencyRequest? _currentEmergencyRequest;
    private DateTimeOffset _phaseEndsAt, _nextBlinkAt;
    private bool _blinkOn;
    private int _serviceIndex;

    /// <summary>Raised whenever the public ampel state changes. The event argument is AmpelReturnClass.</summary>
    public event EventHandler<AmpelReturnClass>? AmpelChaged;

    public AmpelController(AmpelTiming? timing = null)
    {
        _timing = timing ?? new AmpelTiming();
        _timing.Validate();
    }

    public AmpelReturnClass Snapshot { get { lock (_sync) return CreateReturn(); } }
    public bool IsRunning { get { lock (_sync) return _worker is { IsCompleted: false }; } }

    public void SetOperationMode(AmpelOperationMode mode)
    {
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        AmpelReturnClass result;
        lock (_sync)
        {
            _mode = mode;
            _activeGroup = Array.Empty<AmpelSignal>();
            _currentRequest = AmpelRequest.Keine;
            _currentEmergencyRequest = null;
            _phase = mode == AmpelOperationMode.Aus ? AmpelPhase.Aus : AmpelPhase.Grundstellung;
            SetAll(mode == AmpelOperationMode.Aus ? AmpelStateEnum.Aus : AmpelStateEnum.Rot);
            _phaseEndsAt = DateTimeOffset.UtcNow;
            _nextBlinkAt = DateTimeOffset.UtcNow;
            _blinkOn = false;
            _serviceIndex = 0;
            result = CreateReturn();
        }
        Publish(result);
    }

    /// <summary>Normale Anforderung: wird nach abgeschlossener Grün- und Gelbphase entfernt.</summary>
    public void Request(AmpelRequest request)
    {
        if (request == AmpelRequest.Keine || !Enum.IsDefined(request))
            throw new ArgumentOutOfRangeException(nameof(request));
        AmpelReturnClass result;
        lock (_sync)
        {
            if (!_requests.Contains(request)) _requests.Add(request);
            result = CreateReturn();
        }
        Publish(result);
    }

    /// <summary>Aktiviert eine dauerhafte Notfallanforderung. Sie wird nicht automatisch entfernt.</summary>
    public void EmergencyRequest(AmpelEmergencyRequest request)
    {
        if (!Enum.IsDefined(request)) throw new ArgumentOutOfRangeException(nameof(request));
        AmpelReturnClass result;
        lock (_sync)
        {
            if (!_emergencyRequests.Contains(request)) _emergencyRequests.Add(request);
            result = CreateReturn();
        }
        Publish(result);
    }

    /// <summary>Entfernt eine zuvor aktivierte Notfallanforderung.</summary>
    public bool CancelEmergencyRequest(AmpelEmergencyRequest request)
    {
        AmpelReturnClass result;
        bool removed;
        lock (_sync)
        {
            removed = _emergencyRequests.Remove(request);
            if (_currentEmergencyRequest == request && _phase == AmpelPhase.Grundstellung)
                _currentEmergencyRequest = null;
            result = CreateReturn();
        }
        if (removed) Publish(result);
        return removed;
    }

    public bool CancelRequest(AmpelRequest request)
    {
        AmpelReturnClass result;
        bool removed;
        lock (_sync) { removed = _requests.Remove(request); result = CreateReturn(); }
        if (removed) Publish(result);
        return removed;
    }

    public void ClearRequests()
    {
        AmpelReturnClass result;
        lock (_sync) { _requests.Clear(); result = CreateReturn(); }
        Publish(result);
    }

    // Namen der ursprünglichen AmpelLogic-Schnittstelle als direkte Methoden.
    public void Anfrage(AmpelRequest request) => Request(request);
    public void NotfallAnfrage(AmpelEmergencyRequest request) => EmergencyRequest(request);
    public bool NotfallAnfrageLöschen(AmpelEmergencyRequest request) => CancelEmergencyRequest(request);
    public void BetribsModusÄndern(AmpelOperationMode mode) => SetOperationMode(mode);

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

        AmpelReturnClass result;
        lock (_sync)
        {
            SetAll(AmpelStateEnum.Aus);
            _mode = AmpelOperationMode.Aus;
            _phase = AmpelPhase.Aus;
            _activeGroup = Array.Empty<AmpelSignal>();
            _currentRequest = AmpelRequest.Keine;
            _currentEmergencyRequest = null;
            result = CreateReturn();
            _cts?.Dispose(); _cts = null; _worker = null;
        }
        Publish(result);
    }

    private async Task RunAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(_timing.TickInterval);
        while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
        {
            AmpelReturnClass? changed;
            lock (_sync) changed = Advance(DateTimeOffset.UtcNow);
            if (changed is not null) Publish(changed);
        }
    }

    private AmpelReturnClass? Advance(DateTimeOffset now)
    {
        switch (_mode)
        {
            case AmpelOperationMode.Aus: return null;
            case AmpelOperationMode.Standby:
                if (now < _nextBlinkAt) return null;
                _blinkOn = !_blinkOn;
                SetAll(AmpelStateEnum.Rot);
                foreach (var signal in Enum.GetValues<AmpelSignal>())
                    if ((int)signal / 100 == 2 && (int)signal % 10 != 3)
                        _states[signal] = _blinkOn ? AmpelStateEnum.Gelb : AmpelStateEnum.Aus;
                _phase = AmpelPhase.StandbyBlinken;
                _nextBlinkAt = now + _timing.StandbyBlinkInterval;
                return CreateReturn();

            case AmpelOperationMode.Service:
                if (now < _phaseEndsAt) return null;
                var all = Enum.GetValues<AmpelSignal>();
                SetAll(AmpelStateEnum.Rot);
                _states[all[_serviceIndex++ % all.Length]] = AmpelStateEnum.Grün;
                _phase = AmpelPhase.Service;
                _phaseEndsAt = now + _timing.ServiceStep;
                return CreateReturn();

            case AmpelOperationMode.Intervall:
            case AmpelOperationMode.Abfrage:
                return AdvanceNormal(now);
            default: return null;
        }
    }

    private AmpelReturnClass? AdvanceNormal(DateTimeOffset now)
    {
        if (_phase == AmpelPhase.Grundstellung)
        {
            if (now < _phaseEndsAt) return null;

            // Notfälle haben Vorrang vor normalen Anforderungen.
            // Sie bleiben in der Liste und werden nach jedem Umlauf erneut bedient.
            if (_emergencyRequests.Count > 0)
            {
                var emergencySignals = _emergencyRequests
                    .SelectMany(GetEmergencySignals)
                    .Distinct()
                    .ToArray();
                var selection = CompatibleGroupSelector.SelectBestGroup(emergencySignals, _compatibility);
                // Bei Notfällen ausschließlich die explizit angeforderten Fahrzeugsignale
                // schalten. Kompatible Zusatzsignale (insbesondere Fußgänger) bleiben rot.
                var emergencySignalSet = emergencySignals.ToHashSet();
                _activeGroup = selection.Group.Where(emergencySignalSet.Contains).ToArray();
                _currentEmergencyRequest = _emergencyRequests.FirstOrDefault();
                _currentRequest = AmpelRequest.Keine;
            }
            else
            {
                if (_mode == AmpelOperationMode.Intervall && _requests.Count == 0)
                    _requests.AddRange(new[] { AmpelRequest.Anfrage1_11, AmpelRequest.Anfrage1_21 });

                if (_requests.Count == 0)
                {
                    SetAll(AmpelStateEnum.Rot);
                    _phaseEndsAt = now + _timing.TickInterval;
                    return null;
                }

                var requestedSignals = _requests.Select(ToSignal).ToArray();
                var selection = CompatibleGroupSelector.SelectBestGroup(requestedSignals, _compatibility);
                _activeGroup = selection.Group.ToArray();
                _currentRequest = _requests.First(x => selection.MatchedRequests.Contains(ToSignal(x)));
                _currentEmergencyRequest = null;
            }

            SetAll(AmpelStateEnum.Rot);
            foreach (var signal in _activeGroup) _states[signal] = AmpelStateEnum.RotGelb;
            _phase = AmpelPhase.RotGelb;
            _phaseEndsAt = now + _timing.RedYellow;
            return CreateReturn();
        }

        if (now < _phaseEndsAt) return null;
        switch (_phase)
        {
            case AmpelPhase.RotGelb:
                SetAll(AmpelStateEnum.Rot);
                foreach (var signal in _activeGroup) _states[signal] = AmpelStateEnum.Grün;
                // Normale Anforderungen gelten ab dem tatsächlichen Grünbeginn als bedient.
                // Notfallanforderungen bleiben unabhängig davon dauerhaft aktiv.
                if (_currentEmergencyRequest is null)
                {
                    foreach (var signal in _activeGroup)
                        _requests.RemoveAll(x => ToSignal(x) == signal);
                }
                _phase = AmpelPhase.Grün; _phaseEndsAt = now + _timing.Green;
                break;

            case AmpelPhase.Grün:
                foreach (var signal in _activeGroup) _states[signal] = AmpelStateEnum.Gelb;
                _phase = AmpelPhase.Gelb; _phaseEndsAt = now + _timing.Yellow;
                break;

            case AmpelPhase.Gelb:
                SetAll(AmpelStateEnum.Rot);
                _activeGroup = Array.Empty<AmpelSignal>();
                _currentRequest = AmpelRequest.Keine;
                _currentEmergencyRequest = null;
                _phase = AmpelPhase.Grundstellung;
                _phaseEndsAt = now + _timing.AllRed;
                break;
        }
        return CreateReturn();
    }

    private static AmpelSignal ToSignal(AmpelRequest request) => (AmpelSignal)(int)request;

    private static IEnumerable<AmpelSignal> GetEmergencySignals(AmpelEmergencyRequest request) =>
        request switch
        {
            AmpelEmergencyRequest.NotfallAnfrage1_1 => new[] { AmpelSignal.Ampel1_11, AmpelSignal.Ampel1_12 },
            AmpelEmergencyRequest.NotfallAnfrage1_2 => new[] { AmpelSignal.Ampel1_21, AmpelSignal.Ampel1_22 },
            AmpelEmergencyRequest.NotfallAnfrage2_1 => new[] { AmpelSignal.Ampel2_11, AmpelSignal.Ampel2_12 },
            AmpelEmergencyRequest.NotfallAnfrage2_2 => new[] { AmpelSignal.Ampel2_21, AmpelSignal.Ampel2_22 },
            _ => Array.Empty<AmpelSignal>()
        };

    private void SetAll(AmpelStateEnum state)
    {
        foreach (var key in _states.Keys.ToArray()) _states[key] = state;
    }

    private AmpelReturnClass CreateReturn()
    {
        AmpelStateEnum Get(AmpelSignal signal) => _states[signal];
        return new AmpelReturnClass
        {
            Timestamp = DateTimeOffset.Now,
            Ampel1_11 = Get(AmpelSignal.Ampel1_11),
            Ampel1_12 = Get(AmpelSignal.Ampel1_12),
            Ampel1_13 = Get(AmpelSignal.Ampel1_13),
            Ampel1_21 = Get(AmpelSignal.Ampel1_21),
            Ampel1_22 = Get(AmpelSignal.Ampel1_22),
            Ampel1_23 = Get(AmpelSignal.Ampel1_23),
            Ampel2_11 = Get(AmpelSignal.Ampel2_11),
            Ampel2_12 = Get(AmpelSignal.Ampel2_12),
            Ampel2_13 = Get(AmpelSignal.Ampel2_13),
            Ampel2_21 = Get(AmpelSignal.Ampel2_21),
            Ampel2_22 = Get(AmpelSignal.Ampel2_22),
            Ampel2_23 = Get(AmpelSignal.Ampel2_23),
            OperationMode = _mode,
            CurrentRequest = _currentRequest,
            CurrentEmergencyRequest = _currentEmergencyRequest,
            CurrentState = _states.Values.Contains(AmpelStateEnum.Grün) ? AmpelStateEnum.Grün :
                _states.Values.Contains(AmpelStateEnum.RotGelb) ? AmpelStateEnum.RotGelb :
                _states.Values.Contains(AmpelStateEnum.Gelb) ? AmpelStateEnum.Gelb :
                _states.Values.All(x => x == AmpelStateEnum.Aus) ? AmpelStateEnum.Aus :
                AmpelStateEnum.Rot,
            Phase = _phase,
            PendingRequests = _requests.ToArray(),
            PendingEmergencyRequests = _emergencyRequests.ToArray(),
            ActiveGroup = _activeGroup.ToArray(),
            PhaseTimeRemaining = _phaseEndsAt > DateTimeOffset.UtcNow
                ? _phaseEndsAt - DateTimeOffset.UtcNow : TimeSpan.Zero
        };
    }

    private void Publish(AmpelReturnClass result) => AmpelChaged?.Invoke(this, result);
    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);
}
