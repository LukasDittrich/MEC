namespace AmpelLib;

public sealed class AmpelSnapshot : EventArgs
{
    public DateTimeOffset Timestamp { get; init; } = DateTimeOffset.Now;
    public AmpelOperationMode OperationMode { get; init; }
    public AmpelPhase Phase { get; init; }
    public IReadOnlyDictionary<AmpelSignal, AmpelState> Signals { get; init; } = new Dictionary<AmpelSignal, AmpelState>();
    public IReadOnlyList<AmpelSignal> ActiveGroup { get; init; } = Array.Empty<AmpelSignal>();
    public IReadOnlyList<AmpelSignal> PendingRequests { get; init; } = Array.Empty<AmpelSignal>();
    public TimeSpan PhaseTimeRemaining { get; init; }
    public AmpelState this[AmpelSignal signal] => Signals[signal];
}
