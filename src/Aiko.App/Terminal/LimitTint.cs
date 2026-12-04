using System.Windows.Media;

namespace Aiko.App;

/// The quiet violet of an environment near the end of its limit (D-537, D-538). The session list,
/// the frame of the terminal and the tab of the environment take their colours from these brushes,
/// and Set fades all of them at once: the names to LimitSoft, the second lines to LimitMuted, the
/// names of folders and sleeping sessions to LimitQuiet, the frame to LimitLine. Icons and the
/// colours of states keep their own. The brushes stay when the list is drawn anew, so a row drawn
/// in the middle of a fade fades with the rest.
sealed class LimitTint
{
    private readonly (SolidColorBrush Brush, Color Normal, Color Near)[] _all;
    private bool _near;

    public LimitTint()
    {
        Name = Make("InkColor", "LimitSoftColor", out var name);
        Second = Make("MutedColor", "LimitMutedColor", out var second);
        Folder = Make("MutedColor", "LimitQuietColor", out var folder);
        Asleep = Make("QuietTextColor", "LimitQuietColor", out var asleep);
        Line = Make("HairlineColor", "LimitLineColor", out var line);
        _all = [name, second, folder, asleep, line];
    }

    /// The name of a session, of the environment on its tab, and of the session over the terminal.
    public SolidColorBrush Name { get; }

    /// The second line of a row and the key of a new session.
    public SolidColorBrush Second { get; }

    /// The name of a folder in the list.
    public SolidColorBrush Folder { get; }

    /// The name and the second line of a sleeping session (D-538).
    public SolidColorBrush Asleep { get; }

    /// The frame of the terminal.
    public SolidColorBrush Line { get; }

    /// Turns the violet on or off over Motion.Unfold; with motion off it changes at once.
    public void Set(bool near)
    {
        if (near == _near)
        {
            return;
        }

        _near = near;
        foreach (var (brush, normal, violet) in _all)
        {
            if (Motion.IsOn)
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, Motion.To(near ? violet : normal, Motion.Unfold));
            }
            else
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = near ? violet : normal;
            }
        }
    }

    private static SolidColorBrush Make(string normal, string near, out (SolidColorBrush, Color, Color) entry)
    {
        var brush = new SolidColorBrush(Tokens.Colour(normal));
        entry = (brush, Tokens.Colour(normal), Tokens.Colour(near));
        return brush;
    }
}
