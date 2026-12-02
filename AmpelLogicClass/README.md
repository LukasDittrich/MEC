# AmpelLib – Ampel-Backend

Das Backend ist vollständig von WPF getrennt. Die Oberfläche erzeugt einen AmpelController,
abonniert StateChanged und steuert ihn über Request und SetOperationMode.

## Schnellstart

```csharp
var controller = new AmpelController(new AmpelTiming
{
    Green = TimeSpan.FromSeconds(8),
    Yellow = TimeSpan.FromSeconds(2),
    AllRed = TimeSpan.FromSeconds(1),
    RedYellow = TimeSpan.FromSeconds(1)
});

controller.StateChanged += (_, snapshot) =>
{
    // Das Event kann vom aufrufenden oder vom Taktgeber-Thread kommen.
    // WPF-Änderungen deshalb immer über Dispatcher.Invoke/BeginInvoke ausführen.
    var state = snapshot[AmpelSignal.Ampel1_11];
};

await controller.StartAsync();
controller.SetOperationMode(AmpelOperationMode.Abfrage);
controller.Request(AmpelSignal.Ampel1_11);
```

## API

- StartAsync / StopAsync: startet bzw. stoppt den internen Taktgeber.
- SetOperationMode: schaltet den Betriebsmodus um.
- Request: fügt eine Anforderung hinzu; doppelte Anforderungen werden ignoriert.
- CancelRequest / ClearRequests: entfernt Anforderungen.
- Snapshot: liefert einen aktuellen, vom Backend unabhängigen Zustandsabzug.
- StateChanged: wird bei Zustands- und Anforderungsänderungen ausgelöst.

## Betriebsmodi

- Aus: alle Signale sind aus.
- Abfrage: wartet auf Anforderungen; ohne Anforderungen bleibt alles rot.
- Intervall: bedient Anforderungen; wenn keine vorliegen, wird die Hauptstraße (1.11 + 1.21) angefordert.
- Standby: die Fahrzeug-Signale der Nebenstraße blinken gelb; Fußgängersignale bleiben rot.
- Service: schaltet die zwölf Signale einzeln nacheinander auf Grün.

Eine normale Schaltfolge lautet Rot-Gelb → Grün → Gelb → Alles Rot.
Die Gruppenauswahl verwendet die in AmpelCompatibility hinterlegte Matrix und
AlgorithmenLib.Compatibility.

Die Zeiten sind konfigurierbar. Die Standardwerte sind ausschließlich zum Testen gedacht.
Notfallanforderungen und eine vollständige Service-Prüfsequenz sind noch nicht Bestandteil
dieser ersten Backend-Version.
