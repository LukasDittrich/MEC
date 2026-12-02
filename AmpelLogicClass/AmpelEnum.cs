namespace AmpelLib;

public static class AmpelEnum
{
    public enum AmpelStateEnum
    {
        Aus = 0, Rot = 1, Gelb = 2, Grün = 3, RotGelb = 12
    }

    public enum AmpelOperationMode
    {
        Aus = 0, Standby = 1, Intervall = 2, Abfrage = 3, Service = 4
    }

    // Die Zahlen entsprechen der Signalbezeichnung (1.11 -> 111).
    public enum AmpelRequest
    {
        Keine = 0,
        Anfrage1_11 = 111, Anfrage1_12 = 112, Anfrage1_13 = 113,
        Anfrage1_21 = 121, Anfrage1_22 = 122, Anfrage1_23 = 123,
        Anfrage2_11 = 211, Anfrage2_12 = 212, Anfrage2_13 = 213,
        Anfrage2_21 = 221, Anfrage2_22 = 222, Anfrage2_23 = 223
    }

    // Eine Notfallanforderung gilt für eine komplette Fahrtrichtung.
    // Sie bleibt aktiv, bis NotfallAnfrageLöschen aufgerufen wird.
    public enum AmpelEmergencyRequest
    {
        NotfallAnfrage1_1 = 11,
        NotfallAnfrage1_2 = 12,
        NotfallAnfrage2_1 = 21,
        NotfallAnfrage2_2 = 22
    }
}
