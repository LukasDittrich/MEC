using static AmpelLib.AmpelEnum;

namespace AmpelLib;

/// <summary>Vollständiger Zustand der Ampelanlage zum Zeitpunkt des Events.</summary>
public sealed class AmpelReturnClass : EventArgs
{
    public DateTimeOffset Timestamp { get; set; } = DateTimeOffset.Now;

    public AmpelStateEnum Ampel1_11 { get; set; }
    public AmpelStateEnum Ampel1_12 { get; set; }
    public AmpelStateEnum Ampel1_13 { get; set; }
    public AmpelStateEnum Ampel1_21 { get; set; }
    public AmpelStateEnum Ampel1_22 { get; set; }
    public AmpelStateEnum Ampel1_23 { get; set; }
    public AmpelStateEnum Ampel2_11 { get; set; }
    public AmpelStateEnum Ampel2_12 { get; set; }
    public AmpelStateEnum Ampel2_13 { get; set; }
    public AmpelStateEnum Ampel2_21 { get; set; }
    public AmpelStateEnum Ampel2_22 { get; set; }
    public AmpelStateEnum Ampel2_23 { get; set; }

    public AmpelOperationMode OperationMode { get; set; }
    public AmpelRequest CurrentRequest { get; set; }
    public AmpelEmergencyRequest? CurrentEmergencyRequest { get; set; }
    public AmpelStateEnum CurrentState { get; set; }

    public AmpelPhase Phase { get; set; }
    public IReadOnlyList<AmpelRequest> PendingRequests { get; set; } = Array.Empty<AmpelRequest>();
    public IReadOnlyList<AmpelEmergencyRequest> PendingEmergencyRequests { get; set; } = Array.Empty<AmpelEmergencyRequest>();
    public IReadOnlyList<AmpelSignal> ActiveGroup { get; set; } = Array.Empty<AmpelSignal>();
    public TimeSpan PhaseTimeRemaining { get; set; }
}
