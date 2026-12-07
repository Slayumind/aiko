namespace Aiko.Core.Series;

/// Delete and close confirm only by a hold: Enter or the mouse on the red pair, held for two
/// seconds to delete and one to close a session, fills the strip or the row from left to right
/// (D-557, D-561). Released earlier, or Esc, and
/// nothing happens. The clock comes in, so a test holds without waiting. Rows: spec/cases/series,
/// "hold".
public sealed class HoldToConfirm
{
    /// How long the key must stay down to delete: what is deleted does not come back.
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(2);

    /// How long the key must stay down to close a session: it can be found again (D-561).
    public static readonly TimeSpan CloseLength = TimeSpan.FromSeconds(1);

    private readonly Func<DateTimeOffset> _now;
    private DateTimeOffset? _since;

    public HoldToConfirm(Func<DateTimeOffset> now, TimeSpan? length = null)
    {
        _now = now;
        Duration = length ?? Length;
    }

    /// How long this hold must last.
    public TimeSpan Duration { get; }

    /// The key or the mouse is down and the hold has not ended yet.
    public bool Holding => _since is not null && !Confirmed;

    /// The hold lasted its time. It stays so until the next press.
    public bool Confirmed { get; private set; }

    /// How full the strip is, from 0 to 1.
    public double Progress => Confirmed ? 1 : _since is { } since ? Math.Clamp((_now() - since) / Duration, 0, 1) : 0;

    /// The key went down. The repeats of a held key change nothing.
    public void Press()
    {
        if (_since is not null && !Confirmed)
        {
            return;
        }

        Confirmed = false;
        _since = _now();
    }

    /// The key went up, or Esc: a hold that has not ended is dropped and the strip is empty again.
    public void Release()
    {
        if (!Confirmed)
        {
            _since = null;
        }
    }

    /// Asked on every frame while held: true once, at the moment the hold lasted its time.
    public bool Tick()
    {
        if (!Holding || _now() - _since!.Value < Duration)
        {
            return false;
        }

        Confirmed = true;
        return true;
    }
}
