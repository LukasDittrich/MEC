using static AmpelLib.AmpelEnum;

namespace AmpelLib;

/// <summary>
/// Kompatible Fassade mit der ursprünglichen AmpelLogic-Schnittstelle.
/// Die eigentliche Ablaufsteuerung liegt in AmpelController.
/// </summary>
public sealed class AmpelLogic : IAsyncDisposable
{
    public AmpelController Controller { get; }

    public event EventHandler<AmpelReturnClass>? AmpelChaged;

    public AmpelLogic(AmpelTiming? timing = null)
    {
        Controller = new AmpelController(timing);
        Controller.AmpelChaged += (_, result) => AmpelChaged?.Invoke(this, result);
    }

    public Task StartAsync(CancellationToken cancellationToken = default) =>
        Controller.StartAsync(cancellationToken);

    public Task StopAsync() => Controller.StopAsync();

    public void Anfrage(AmpelRequest request) => Controller.Anfrage(request);

    public void NotfallAnfrage(AmpelEmergencyRequest request) =>
        Controller.NotfallAnfrage(request);

    public bool NotfallAnfrageLöschen(AmpelEmergencyRequest request) =>
        Controller.NotfallAnfrageLöschen(request);

    public void BetribsModusÄndern(AmpelOperationMode mode) =>
        Controller.BetribsModusÄndern(mode);

    public ValueTask DisposeAsync() => Controller.DisposeAsync();
}
