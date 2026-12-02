# AmpelLib – Ampel-Backend

Das Backend ist von WPF getrennt. Die Rückgabe erfolgt bewusst über die ursprüngliche
\`AmpelReturnClass\`. Das Event \`AmpelChaged\` liefert bei jeder Zustands- oder
Anforderungsänderung genau diese Klasse.

## Schnellstart

\`\`\`csharp
var ampel = new AmpelLogic();

ampel.AmpelChaged += (_, status) =>
{
    // WPF-Änderungen über Dispatcher auf den UI-Thread bringen.
    AmpelStateEnum state = status.Ampel1_11;
};

await ampel.StartAsync();
ampel.BetribsModusÄndern(AmpelOperationMode.Abfrage);
ampel.Anfrage(AmpelRequest.Anfrage1_11);

// Dauerhafte Notfallanforderung:
ampel.NotfallAnfrage(AmpelEmergencyRequest.NotfallAnfrage1_1);
// ... später explizit beenden:
ampel.NotfallAnfrageLöschen(AmpelEmergencyRequest.NotfallAnfrage1_1);
\`\`\`

## Rückgabe

\`AmpelReturnClass\` enthält alle zwölf einzelnen Ampelzustände sowie Betriebsmodus,
aktuelle normale bzw. Notfallanforderung, aktuelle Phase, aktive Signalgruppe,
Warteschlangen und verbleibende Phasenzeit.

## Anforderungen

- Normale Anforderungen werden aufgenommen und beim Beginn ihrer Grünphase aus der
  normalen Warteschlange entfernt. Die zugehörige Grün- und Gelbphase läuft regulär weiter.
- Notfallanforderungen bleiben dauerhaft in ihrer Liste, auch nach einer Grünphase.
  Erst \`NotfallAnfrageLöschen\` entfernt sie.
- Notfallanforderungen haben Vorrang vor normalen Anforderungen.
- Bei Notfallanforderungen werden nur die angeforderten Fahrzeugsignale geschaltet;
  Fußgängersignale bleiben rot.
- Doppelte Anforderungen werden nicht mehrfach eingetragen.

## Betriebsmodi

- Aus: alle Signale aus.
- Abfrage: wartet auf Anforderungen; ohne Anforderungen bleibt alles rot.
- Intervall: bedient Anforderungen; wenn keine vorliegen, wird die Hauptstraße (1.11 + 1.21) angefordert.
- Standby: die Fahrzeug-Signale der Nebenstraße blinken gelb; Fußgängersignale bleiben rot.
- Service: schaltet die zwölf Signale einzeln nacheinander auf Grün.

Normale Schaltfolge: Rot-Gelb → Grün → Gelb → Alles Rot.
Die Gruppenauswahl nutzt die Matrix in \`AmpelCompatibility\` und \`AlgorithmenLib.Compatibility\`.

Alle Schaltzeiten sind über \`AmpelTiming\` konfigurierbar. Standardwerte sind Testwerte.
