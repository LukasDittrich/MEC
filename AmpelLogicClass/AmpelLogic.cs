namespace AmpelLib;

/// <summary>
/// Compatibility facade for callers that previously used AmpelLogic.
/// New code should use AmpelController directly.
/// </summary>
[Obsolete("Use AmpelController. AmpelLogic will be removed in a future version.")]
public sealed class AmpelLogic : IAsyncDisposable
{
    public AmpelController Controller { get; }

    public AmpelLogic(AmpelTiming? timing = null)
    {
        Controller = new AmpelController(timing);
    }

    public Task StartAsync(CancellationToken cancellationToken = default) =>
        Controller.StartAsync(cancellationToken);

    public Task StopAsync() => Controller.StopAsync();

    public ValueTask DisposeAsync() => Controller.DisposeAsync();
}
