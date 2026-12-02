namespace AmpelLib;

/// <summary>Konfigurierbare Schaltzeiten; Standardwerte sind Testwerte.</summary>
public sealed class AmpelTiming
{
    public TimeSpan Green { get; init; } = TimeSpan.FromSeconds(8);
    public TimeSpan Yellow { get; init; } = TimeSpan.FromSeconds(2);
    public TimeSpan AllRed { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan RedYellow { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan StandbyBlinkInterval { get; init; } = TimeSpan.FromMilliseconds(500);
    public TimeSpan ServiceStep { get; init; } = TimeSpan.FromSeconds(1);
    public TimeSpan TickInterval { get; init; } = TimeSpan.FromMilliseconds(50);

    internal void Validate()
    {
        if (Green <= TimeSpan.Zero || Yellow <= TimeSpan.Zero || AllRed < TimeSpan.Zero ||
            RedYellow < TimeSpan.Zero || StandbyBlinkInterval <= TimeSpan.Zero ||
            ServiceStep <= TimeSpan.Zero || TickInterval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(AmpelTiming), "Ungültige Schaltzeit.");
    }
}
