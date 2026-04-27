namespace ChessArena.Core.Services;

// Runtime-adjustable knobs for the ladder match loop.
// Lives as a singleton so both the /settings page and the arbiter loop
// observe the same instance.
public class LadderSettings
{
    private volatile bool _enabled = true;
    private int _delaySeconds = 3;

    // When false the ladder loop skips auto-pairing. User-initiated custom
    // matches still run via the queue.
    public bool Enabled
    {
        get => _enabled;
        set => _enabled = value;
    }

    // Seconds between successive ladder matches. Clamped to [1, 120].
    public int DelaySeconds
    {
        get => _delaySeconds;
        set => _delaySeconds = Math.Clamp(value, 1, 120);
    }
}
