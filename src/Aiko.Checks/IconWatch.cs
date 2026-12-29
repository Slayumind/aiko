namespace Aiko.Checks;

/// The icons a window shows, read one after another. Explorer reads an icon a little after it changes, so
/// each must live a while after a newer one took its place (ReplacedIcons). An icon last seen longer ago
/// than that may be gone: on a busy machine the walk itself lasts longer than an icon has to live.
sealed class IconWatch(Func<IntPtr, bool> alive, TimeSpan lives)
{
    private readonly HashSet<IntPtr> _all = [];
    private readonly Dictionary<IntPtr, long> _young = [];

    public int Seen => _all.Count;

    public bool AllLived { get; private set; } = true;

    /// The icon the window has at a time in milliseconds. It was replaced after this moment at the
    /// earliest, so until now + lives nobody may destroy it.
    public void Look(IntPtr icon, long now)
    {
        if (icon != IntPtr.Zero)
        {
            _all.Add(icon);
            _young[icon] = now;
        }

        foreach (var (old, last) in _young.ToList())
        {
            if (now - last > lives.TotalMilliseconds)
            {
                _young.Remove(old);
            }
            else
            {
                AllLived &= alive(old);
            }
        }
    }
}
