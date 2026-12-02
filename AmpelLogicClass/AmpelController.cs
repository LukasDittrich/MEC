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
    private int _intervalIndex;
    private bool _partialTransition;
    private AmpelSignal[] _transitionOutGroup = Array.Empty<AmpelSignal>();
    private AmpelSignal[] _transitionInGroup = Array.Empty<AmpelSignal>();
    private AmpelSignal[] _plannedGroup = Array.Empty<AmpelSignal>();
    private AmpelRequest _plannedRequest = AmpelRequest.Keine;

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
            var now = DateTimeOffset.UtcNow;
            _mode = mode;

            // - Ein geplanter Einzelsignalwechsel behält seine vollständigen Sicherheitszeiten.
            if (_partialTransition && _emergencyRequests.Count == 0)
            {
                // - Der laufende Teilwechsel wird im neuen Betriebsmodus unverändert beendet.
            }
            // - Eine bereits laufende Gelbphase bleibt auch bei Notfall und Moduswechsel bestehen.
            else if (_emergencyRequests.Count > 0 &&
                (_phase == AmpelPhase.Gelb || _phase == AmpelPhase.RotGelb || _phase == AmpelPhase.Grundstellung))
            {
                // - Laufende Gelb- und Rot-Gelb-Übergänge auch bei Moduswechsel vollständig beenden.
            }
            // - Aktive Notfälle behalten unabhängig vom Betriebsmodus Vorrang, sobald Gelb beendet ist.
            else if (_emergencyRequests.Count > 0)
            {
                ApplyEmergencyState(now);
            }
            // - Laufendes Grün wird beim Moduswechsel zuerst regulär gelb.
            // - Die begonnene Gelbzeit läuft vollständig ab.
            else if (_phase == AmpelPhase.Grün ||
                     (_phase == AmpelPhase.Service && _states.Values.Contains(AmpelStateEnum.Grün)))
            {
                // - Auch ein gerade grünes Servicesignal muss vor dem Moduswechsel gelb werden.
                foreach (var signal in _states.Where(x => x.Value == AmpelStateEnum.Grün).Select(x => x.Key))
                    _states[signal] = AmpelStateEnum.Gelb;
                _phase = AmpelPhase.Gelb;
                _phaseEndsAt = now + _timing.Yellow;
            }
            // - Eine bereits laufende Gelb- oder Rot-Gelb-Phase wird nicht zurückgesetzt.
            else if (_phase != AmpelPhase.Gelb && _phase != AmpelPhase.RotGelb)
            {
                _activeGroup = Array.Empty<AmpelSignal>();
                _currentRequest = AmpelRequest.Keine;
                _currentEmergencyRequest = null;
                _phase = mode == AmpelOperationMode.Aus ? AmpelPhase.Aus : AmpelPhase.Grundstellung;
                SetAll(mode == AmpelOperationMode.Aus ? AmpelStateEnum.Aus : AmpelStateEnum.Rot);
                _phaseEndsAt = now;
            }

            // - Blink- und Service-Takt für den neuen Modus neu starten.
            _nextBlinkAt = now;
            _blinkOn = false;
            _serviceIndex = 0;
            result = CreateReturn();
        }
        Publish(result);
    }

    /// <summary>Normale Anforderung: wird nach dem tatsächlichen Grünbeginn aus der Warteliste entfernt.</summary>
    public void Request(AmpelRequest request)
    {
        if (request == AmpelRequest.Keine || !Enum.IsDefined(request))
            throw new ArgumentOutOfRangeException(nameof(request));
        AmpelReturnClass result;
        lock (_sync)
        {
            // - Anforderungen für bereits grüne Signale sind erfüllt und werden nicht erneut eingereiht.
            var requestedSignal = ToSignal(request);
            if (_states[requestedSignal] != AmpelStateEnum.Grün && !_requests.Contains(request))
                _requests.Add(request);
            result = CreateReturn();
        }
        Publish(result);
    }

    /// <summary>Aktiviert eine dauerhafte Notfallanforderung. Sie wird nur manuell gelöscht.</summary>
    public void EmergencyRequest(AmpelEmergencyRequest request)
    {
        if (!Enum.IsDefined(request)) throw new ArgumentOutOfRangeException(nameof(request));
        AmpelReturnClass result;
        lock (_sync)
        {
            // - Notfall einmalig registrieren.
            if (!_emergencyRequests.Contains(request)) _emergencyRequests.Add(request);

            var now = DateTimeOffset.UtcNow;
            _partialTransition = false;
            if (_phase == AmpelPhase.Grün)
            {
                // - Grün-Timer sofort abbrechen und alle aktuell grünen Signale auf Gelb schalten.
                // - Nach Gelb folgen All-Rot und Rot-Gelb, bevor der Notfall Grün erhält.
                foreach (var signal in _states.Where(x => x.Value == AmpelStateEnum.Grün).Select(x => x.Key))
                    _states[signal] = AmpelStateEnum.Gelb;
                _phase = AmpelPhase.Gelb;
                _phaseEndsAt = now + _timing.Yellow;
            }
            else if (_phase == AmpelPhase.RotGelb &&
                     (_emergencyRequests.Count != 1 || _currentEmergencyRequest is null))
            {
                // - Normales Rot-Gelb abbrechen oder bei mehreren Notfällen auf All-Rot zurückfallen.
                BeginEmergencyTransition(now);
            }
            else if (_phase != AmpelPhase.Gelb && _phase != AmpelPhase.RotGelb &&
                     !(_phase == AmpelPhase.Grundstellung && now < _phaseEndsAt))
            {
                // - Bei bereits bestehendem All-Rot direkt Rot-Gelb starten.
                BeginEmergencyTransition(now);
            }
            // - Laufende Gelb-, Rot-Gelb- und All-Rot-Sicherheitszeiten bleiben erhalten.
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
            var now = DateTimeOffset.UtcNow;
            // - Vor dem Entfernen feststellen, ob genau diese Anforderung gerade Grün hält.
            var wasActiveGreen = _phase == AmpelPhase.Grün && _currentEmergencyRequest == request;
            removed = _emergencyRequests.Remove(request);
            if (removed)
            {
                if (wasActiveGreen)
                {
                    // - Eine aufgehobene Notfallfreigabe muss erst die vollständige Gelbzeit durchlaufen.
                    foreach (var signal in _activeGroup) _states[signal] = AmpelStateEnum.Gelb;
                    _phase = AmpelPhase.Gelb;
                    _phaseEndsAt = now + _timing.Yellow;
                }
                else if (_phase == AmpelPhase.Gelb)
                {
                    // - Eine bereits laufende Gelbphase wird auch beim Löschen vollständig beendet.
                }
                else if (_emergencyRequests.Count > 0)
                {
                    // - Verbleibenden Notfall sicher über Rot-Gelb neu freigeben.
                    BeginEmergencyTransition(now);
                }
                else
                {
                    // - Ohne aktive Notfälle bleibt die Anlage auf Rot bzw. im Modus Aus dunkel.
                    _activeGroup = Array.Empty<AmpelSignal>();
                    _currentEmergencyRequest = null;
                    _currentRequest = AmpelRequest.Keine;
                    _phase = _mode == AmpelOperationMode.Aus ? AmpelPhase.Aus : AmpelPhase.Grundstellung;
                    SetAll(_mode == AmpelOperationMode.Aus ? AmpelStateEnum.Aus : AmpelStateEnum.Rot);
                    _phaseEndsAt = now + _timing.AllRed;
                }
            }
            result = CreateReturn();
        }
        if (removed) Publish(result);
        return removed;
    }

    public bool CancelRequest(AmpelRequest request)
    {
        AmpelReturnClass result;
        bool removed;
        lock (_sync)
        {
            // - Normale Anforderung aus der Warteliste entfernen.
            removed = _requests.Remove(request);
            result = CreateReturn();
        }
        if (removed) Publish(result);
        return removed;
    }

    public void ClearRequests()
    {
        AmpelReturnClass result;
        lock (_sync)
        {
            // - Alle normalen Anforderungen verwerfen.
            _requests.Clear();
            result = CreateReturn();
        }
        Publish(result);
    }

    // - Kompatibilitätsnamen der ursprünglichen AmpelLogic-Schnittstelle.
    public void Anfrage(AmpelRequest request) => Request(request);
    public void NotfallAnfrage(AmpelEmergencyRequest request) => EmergencyRequest(request);
    public bool NotfallAnfrageLöschen(AmpelEmergencyRequest request) => CancelEmergencyRequest(request);
    public void BetribsModusÄndern(AmpelOperationMode mode) => SetOperationMode(mode);

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            // - Hintergrundschleife nur einmal starten.
            if (_worker is { IsCompleted: false }) return Task.CompletedTask;
            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _worker = RunAsync(_cts.Token);
        }
        return Task.CompletedTask;
    }

    public async Task StopAsync()
    {
        Task? worker;
        lock (_sync)
        {
            // - Hintergrundschleife beenden.
            _cts?.Cancel();
            worker = _worker;
        }
        if (worker is not null)
        {
            try { await worker.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }

        AmpelReturnClass result;
        lock (_sync)
        {
            // - Anlage vollständig ausschalten und Laufzeitressourcen freigeben.
            SetAll(AmpelStateEnum.Aus);
            _mode = AmpelOperationMode.Aus;
            _phase = AmpelPhase.Aus;
            _activeGroup = Array.Empty<AmpelSignal>();
            _currentRequest = AmpelRequest.Keine;
            _currentEmergencyRequest = null;
            result = CreateReturn();
            _cts?.Dispose();
            _cts = null;
            _worker = null;
        }
        Publish(result);
    }

    private async Task RunAsync(CancellationToken token)
    {
        // - Taktgeber für die zyklische Zustandsverarbeitung.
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
        // - Teilwechsel behandeln einzelne Gelb- und Rot-Gelb-Signale, während kompatible Grünsignale bleiben.
        if (_emergencyRequests.Count == 0 && _partialTransition)
            return AdvancePartialTransition(now);

        // - Notfälle bleiben dauerhaft aktiv; ihre Übergangsphasen werden aber vollständig abgearbeitet.
        if (_emergencyRequests.Count > 0)
        {
            if (_phase == AmpelPhase.Gelb)
            {
                // - Nach Gelb zunächst All-Rot und die Räumzeit abwarten.
                if (now < _phaseEndsAt) return null;
                SetAll(AmpelStateEnum.Rot);
                _activeGroup = Array.Empty<AmpelSignal>();
                _currentEmergencyRequest = null;
                _phase = AmpelPhase.Grundstellung;
                _phaseEndsAt = now + _timing.AllRed;
                return CreateReturn();
            }

            if (_phase == AmpelPhase.Grundstellung)
            {
                // - Nach All-Rot die Notfallrichtung mit Rot-Gelb vorbereiten.
                if (now < _phaseEndsAt) return null;
                BeginEmergencyTransition(now);
                return CreateReturn();
            }

            if (_phase == AmpelPhase.RotGelb)
            {
                // - Erst nach vollständigem Rot-Gelb darf die Notfallrichtung Grün erhalten.
                if (now < _phaseEndsAt) return null;
                ApplyEmergencyState(now);
                return CreateReturn();
            }

            // - Eine bereits freigegebene Notfallrichtung bleibt dauerhaft Grün.
            return null;
        }

        // - Eine begonnene normale Gelbphase wird vollständig beendet.
        if (_phase == AmpelPhase.Gelb)
        {
            if (now < _phaseEndsAt) return null;

            // - Ohne Notfall nach Gelb auf All-Rot bzw. im Modus Aus auf Dunkel wechseln.
            SetAll(_mode == AmpelOperationMode.Aus ? AmpelStateEnum.Aus : AmpelStateEnum.Rot);
            _activeGroup = Array.Empty<AmpelSignal>();
            _currentRequest = AmpelRequest.Keine;
            _currentEmergencyRequest = null;
            _phase = _mode == AmpelOperationMode.Aus ? AmpelPhase.Aus : AmpelPhase.Grundstellung;
            _phaseEndsAt = now + _timing.AllRed;
            return CreateReturn();
        }

        switch (_mode)
        {
            case AmpelOperationMode.Aus:
                // - Im ausgeschalteten Modus bleiben sämtliche Signale dunkel.
                return null;

            case AmpelOperationMode.Standby:
                // - Nur die vorgesehenen Fahrzeugampeln blinken gelb; alle übrigen bleiben aus.
                if (now < _nextBlinkAt) return null;
                _blinkOn = !_blinkOn;
                SetAll(AmpelStateEnum.Aus);
                foreach (var signal in Enum.GetValues<AmpelSignal>())
                    if ((int)signal / 100 == 2 && (int)signal % 10 != 3)
                        _states[signal] = _blinkOn ? AmpelStateEnum.Gelb : AmpelStateEnum.Aus;
                _phase = AmpelPhase.StandbyBlinken;
                _nextBlinkAt = now + _timing.StandbyBlinkInterval;
                return CreateReturn();

            case AmpelOperationMode.Service:
                // - Servicebetrieb schaltet jeweils ein Signal für die eingestellte Schrittzeit.
                if (now < _phaseEndsAt) return null;
                var all = Enum.GetValues<AmpelSignal>();
                SetAll(AmpelStateEnum.Rot);
                _states[all[_serviceIndex++ % all.Length]] = AmpelStateEnum.Grün;
                _phase = AmpelPhase.Service;
                _phaseEndsAt = now + _timing.ServiceStep;
                return CreateReturn();

            case AmpelOperationMode.Intervall:
            case AmpelOperationMode.Abfrage:
                // - Beide regulären Betriebsarten verwenden dieselbe sichere Phasensteuerung.
                return AdvanceNormal(now);

            default:
                return null;
        }
    }

    private AmpelReturnClass? AdvanceNormal(DateTimeOffset now)
    {
        if (_phase == AmpelPhase.Grundstellung)
        {
            // - All-Rot-Zeit vor dem nächsten Signalwechsel abwarten.
            if (now < _phaseEndsAt) return null;

            if (_mode == AmpelOperationMode.Intervall && _requests.Count == 0)
            {
                // - Im Intervallmodus die nächste Signalnummer aus der fortlaufenden Runde anfordern.
                AddNextIntervalRequest();
            }

            if (_requests.Count == 0)
            {
                // - Ohne normale Anforderung bleibt die Anlage auf All-Rot.
                SetAll(AmpelStateEnum.Rot);
                _phaseEndsAt = now + _timing.TickInterval;
                return null;
            }

            // - Eine kompatible Gruppe aus den aktuell wartenden Anforderungen auswählen.
            var requestedSignals = _requests.Select(ToSignal).ToArray();
            var selection = CompatibleGroupSelector.SelectBestGroup(requestedSignals, _compatibility);
            _activeGroup = selection.Group.ToArray();
            _currentRequest = _requests.First(x => selection.MatchedRequests.Contains(ToSignal(x)));
            _currentEmergencyRequest = null;

            // - Vor dem Freigeben alle Signale sperren und die Rot-Gelb-Phase starten.
            SetAll(AmpelStateEnum.Rot);
            foreach (var signal in _activeGroup) _states[signal] = AmpelStateEnum.RotGelb;
            _phase = AmpelPhase.RotGelb;
            _phaseEndsAt = now + _timing.RedYellow;
            return CreateReturn();
        }

        // - Laufende Phasen erst nach Ablauf ihrer jeweiligen Zeit weiterschalten.
        if (now < _phaseEndsAt) return null;

        switch (_phase)
        {
            case AmpelPhase.RotGelb:
                // - Freigegebene Gruppe auf Grün schalten; übrige Signale bleiben rot.
                SetAll(AmpelStateEnum.Rot);
                foreach (var signal in _activeGroup) _states[signal] = AmpelStateEnum.Grün;

                // - Normale Anforderungen beim tatsächlichen Grünbeginn aus der Warteliste entfernen.
                foreach (var signal in _activeGroup)
                    _requests.RemoveAll(x => ToSignal(x) == signal);

                _phase = AmpelPhase.Grün;
                _phaseEndsAt = now + _timing.Green;
                break;

            case AmpelPhase.Grün:
                // - Während Grün die älteste wartende Anforderung vorausschauend einplanen.
                if (_mode == AmpelOperationMode.Intervall && _requests.Count == 0)
                    AddNextIntervalRequest();

                // - Ohne wartende Anforderung bleibt die aktuelle Grünphase unbegrenzt bestehen.
                if (_requests.Count == 0)
                {
                    _phaseEndsAt = now + _timing.Green;
                    return null;
                }

                BeginPartialTransition(now);
                break;
        }
        return CreateReturn();
    }

    private void AddNextIntervalRequest()
    {
        // - Im Intervallmodus die nächste Signalnummer aus der fortlaufenden Runde anfordern.
        var intervalRequests = Enum.GetValues<AmpelRequest>()
            .Where(x => x != AmpelRequest.Keine)
            .ToArray();
        _requests.Add(intervalRequests[_intervalIndex % intervalRequests.Length]);
        _intervalIndex = (_intervalIndex + 1) % intervalRequests.Length;
    }

    private void BeginPartialTransition(DateTimeOffset now)
    {
        // - Die älteste Anforderung ist der feste Ausgangspunkt der nächsten kompatiblen Gruppe.
        _plannedRequest = _requests[0];
        var firstSignal = ToSignal(_plannedRequest);
        var planned = new List<AmpelSignal> { firstSignal };

        // - Bereits grüne Signale bleiben erhalten, sofern sie mit der ältesten Anforderung kompatibel sind.
        foreach (var signal in _activeGroup)
        {
            if (!planned.Contains(signal) &&
                planned.All(existing => _compatibility.CanCombine(existing, signal)))
                planned.Add(signal);
        }

        // - Weitere wartende Anforderungen nur ergänzen, wenn sie zur gesamten Gruppe passen.
        foreach (var request in _requests.Skip(1))
        {
            var signal = ToSignal(request);
            if (!planned.Contains(signal) &&
                planned.All(existing => _compatibility.CanCombine(existing, signal)))
                planned.Add(signal);
        }

        // - Zusätzliche kompatible Signale wie bei der bisherigen Gruppenwahl berücksichtigen.
        foreach (var signal in _compatibility.Items)
        {
            if (!planned.Contains(signal) &&
                planned.All(existing => _compatibility.CanCombine(existing, signal)))
                planned.Add(signal);
        }

        _plannedGroup = planned.ToArray();
        _transitionOutGroup = _activeGroup.Where(x => !_plannedGroup.Contains(x)).ToArray();
        _transitionInGroup = _plannedGroup.Where(x => !_activeGroup.Contains(x)).ToArray();

        // - Anforderungen, die bereits durch die bestehende Grünphase erfüllt sind, verwerfen.
        foreach (var signal in _activeGroup)
            _requests.RemoveAll(x => ToSignal(x) == signal);

        _partialTransition = true;

        if (_transitionOutGroup.Length > 0)
        {
            // - Nur die nicht mehr benötigten Grünsignale auf Gelb schalten.
            foreach (var signal in _transitionOutGroup)
                _states[signal] = AmpelStateEnum.Gelb;
            _phase = AmpelPhase.Gelb;
            _phaseEndsAt = now + _timing.Yellow;
            return;
        }

        if (_transitionInGroup.Length > 0)
        {
            // - Neue Signale mit Rot-Gelb vorbereiten; bestehende kompatible Grünsignale bleiben grün.
            foreach (var signal in _transitionInGroup)
                _states[signal] = AmpelStateEnum.RotGelb;
            _phase = AmpelPhase.RotGelb;
            _phaseEndsAt = now + _timing.RedYellow;
            return;
        }

        // - Falls die älteste Anforderung bereits durch die aktive Gruppe erfüllt ist, Grün fortsetzen.
        _requests.RemoveAll(x => _plannedGroup.Contains(ToSignal(x)));
        _activeGroup = _plannedGroup;
        _partialTransition = false;
        _phase = AmpelPhase.Grün;
        _phaseEndsAt = now + _timing.Green;
    }

    private AmpelReturnClass? AdvancePartialTransition(DateTimeOffset now)
    {
        // - Laufende Gelb- und Rot-Gelb-Zeiten niemals verkürzen.
        if (now < _phaseEndsAt) return null;

        if (_phase == AmpelPhase.Gelb)
        {
            // - Ausfahrende Signale werden rot; kompatible Grünsignale bleiben unverändert grün.
            foreach (var signal in _transitionOutGroup)
                _states[signal] = AmpelStateEnum.Rot;

            if (_transitionInGroup.Length > 0)
            {
                // - Zwischen Gelb und Rot-Gelb die vollständige All-Rot-Räumzeit einhalten.
                _phase = AmpelPhase.Grundstellung;
                _phaseEndsAt = now + _timing.AllRed;
                return CreateReturn();
            }
        }
        else if (_phase == AmpelPhase.Grundstellung)
        {
            // - Nach All-Rot die neuen Signale mit Rot-Gelb vorbereiten.
            foreach (var signal in _transitionInGroup)
                _states[signal] = AmpelStateEnum.RotGelb;
            _phase = AmpelPhase.RotGelb;
            _phaseEndsAt = now + _timing.RedYellow;
            return CreateReturn();
        }
        else if (_phase == AmpelPhase.RotGelb)
        {
            // - Neue Signale erhalten Grün, ohne die erhaltenen Grünsignale zu unterbrechen.
            foreach (var signal in _transitionInGroup)
                _states[signal] = AmpelStateEnum.Grün;
        }

        // - Neue aktive Gruppe übernehmen und nur die tatsächlich freigegebenen Anforderungen entfernen.
        foreach (var signal in _plannedGroup)
            _requests.RemoveAll(x => ToSignal(x) == signal);
        _activeGroup = _plannedGroup.ToArray();
        _currentRequest = _plannedRequest;
        _currentEmergencyRequest = null;
        _partialTransition = false;
        _transitionOutGroup = Array.Empty<AmpelSignal>();
        _transitionInGroup = Array.Empty<AmpelSignal>();
        _plannedGroup = Array.Empty<AmpelSignal>();
        _plannedRequest = AmpelRequest.Keine;

        // - Wurde während des Teilwechsels ausgeschaltet, erst nach dem sicheren Übergang dunkel schalten.
        if (_mode == AmpelOperationMode.Aus)
        {
            SetAll(AmpelStateEnum.Aus);
            _activeGroup = Array.Empty<AmpelSignal>();
            _currentRequest = AmpelRequest.Keine;
            _phase = AmpelPhase.Aus;
            _phaseEndsAt = DateTimeOffset.MaxValue;
            return CreateReturn();
        }

        _phase = AmpelPhase.Grün;
        _phaseEndsAt = now + _timing.Green;
        return CreateReturn();
    }

    private void BeginEmergencyTransition(DateTimeOffset now)
    {
        // - Vor der Notfallfreigabe alle Signale sperren und den normalen Anforderungszustand verlassen.
        SetAll(AmpelStateEnum.Rot);
        _currentRequest = AmpelRequest.Keine;
        _phaseEndsAt = DateTimeOffset.MaxValue;

        if (_emergencyRequests.Count != 1)
        {
            // - Bei mehreren gleichzeitigen Notfällen bleibt die komplette Anlage auf Rot.
            _activeGroup = Array.Empty<AmpelSignal>();
            _currentEmergencyRequest = null;
            _phase = AmpelPhase.Grundstellung;
            return;
        }

        // - Eine einzelne Notfallrichtung erhält zuerst Rot-Gelb.
        _currentEmergencyRequest = _emergencyRequests[0];
        _activeGroup = GetEmergencySignals(_currentEmergencyRequest.Value).ToArray();
        foreach (var signal in _activeGroup)
            _states[signal] = AmpelStateEnum.RotGelb;
        _phase = AmpelPhase.RotGelb;
        _phaseEndsAt = now + _timing.RedYellow;
    }

    private void ApplyEmergencyState(DateTimeOffset now)
    {
        // - Nach vollständig abgelaufenem Rot-Gelb die Notfallrichtung dauerhaft Grün schalten.
        SetAll(AmpelStateEnum.Rot);
        _currentRequest = AmpelRequest.Keine;
        _phaseEndsAt = DateTimeOffset.MaxValue;

        if (_emergencyRequests.Count != 1)
        {
            // - Bei mehreren gleichzeitigen Notfällen bleibt die komplette Anlage auf Rot.
            _activeGroup = Array.Empty<AmpelSignal>();
            _currentEmergencyRequest = null;
            _phase = AmpelPhase.Grundstellung;
            return;
        }

        // - Genau eine Notfallrichtung erhält dauerhaft Grün; alle anderen Signale bleiben rot.
        _currentEmergencyRequest = _emergencyRequests[0];
        _activeGroup = GetEmergencySignals(_currentEmergencyRequest.Value).ToArray();
        foreach (var signal in _activeGroup)
            _states[signal] = AmpelStateEnum.Grün;
        _phase = AmpelPhase.Grün;
    }

    private static AmpelSignal ToSignal(AmpelRequest request) => (AmpelSignal)(int)request;

    private static IEnumerable<AmpelSignal> GetEmergencySignals(AmpelEmergencyRequest request) =>
        request switch
        {
            // - Notfallrichtung 1.1: die beiden zugehörigen Fahrzeugampeln.
            AmpelEmergencyRequest.NotfallAnfrage1_1 => new[] { AmpelSignal.Ampel1_11, AmpelSignal.Ampel1_12 },
            // - Notfallrichtung 1.2: die beiden zugehörigen Fahrzeugampeln.
            AmpelEmergencyRequest.NotfallAnfrage1_2 => new[] { AmpelSignal.Ampel1_21, AmpelSignal.Ampel1_22 },
            // - Notfallrichtung 2.1: die beiden zugehörigen Fahrzeugampeln.
            AmpelEmergencyRequest.NotfallAnfrage2_1 => new[] { AmpelSignal.Ampel2_11, AmpelSignal.Ampel2_12 },
            // - Notfallrichtung 2.2: die beiden zugehörigen Fahrzeugampeln.
            AmpelEmergencyRequest.NotfallAnfrage2_2 => new[] { AmpelSignal.Ampel2_21, AmpelSignal.Ampel2_22 },
            _ => Array.Empty<AmpelSignal>()
        };

    private void SetAll(AmpelStateEnum state)
    {
        // - Einheitlichen Zustand auf alle zwölf Signale anwenden.
        foreach (var key in _states.Keys.ToArray()) _states[key] = state;
    }

    private AmpelReturnClass CreateReturn()
    {
        // - Internen Signalzustand in das öffentliche Snapshot-Objekt übertragen.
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
            PhaseTimeRemaining = _phaseEndsAt > DateTimeOffset.UtcNow &&
                _phaseEndsAt != DateTimeOffset.MaxValue
                ? _phaseEndsAt - DateTimeOffset.UtcNow : TimeSpan.Zero
        };
    }

    private void Publish(AmpelReturnClass result) => AmpelChaged?.Invoke(this, result);
    public async ValueTask DisposeAsync() => await StopAsync().ConfigureAwait(false);
}
