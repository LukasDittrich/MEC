namespace AmpelLib;

public enum AmpelSignal
{
    Ampel1_11 = 111, Ampel1_12 = 112, Ampel1_13 = 113,
    Ampel1_21 = 121, Ampel1_22 = 122, Ampel1_23 = 123,
    Ampel2_11 = 211, Ampel2_12 = 212, Ampel2_13 = 213,
    Ampel2_21 = 221, Ampel2_22 = 222, Ampel2_23 = 223
}

public enum AmpelState { Aus = 0, Rot = 1, Gelb = 2, Gruen = 3, RotGelb = 12 }
public enum AmpelOperationMode { Aus = 0, Standby = 1, Intervall = 2, Abfrage = 3, Service = 4 }
public enum AmpelPhase { Aus, Grundstellung, RotGelb, Gruen, Gelb, StandbyBlinken, Service }
