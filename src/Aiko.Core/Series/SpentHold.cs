namespace Aiko.Core.Series;

/// The key of a hold that was confirmed is spent until it goes up. The step it confirmed hands the
/// keys to something else, the next session or a field, and the system goes on repeating the key
/// that is still down. Rows: spec/cases/series, "spent".
public sealed class SpentHold
{
    /// The key is spent: its repeats belong to nobody.
    public bool Spent { get; private set; }

    /// A hold was confirmed, by the key or by the mouse: only a key that is down is spent.
    public void Confirm(bool keyDown) => Spent = keyDown;

    /// The key went down, or the system repeated it. True when nobody must get it. A first press
    /// means the key went up unseen, in another window.
    public bool Down(bool repeat)
    {
        Spent &= repeat;
        return Spent;
    }

    public void Up() => Spent = false;
}
