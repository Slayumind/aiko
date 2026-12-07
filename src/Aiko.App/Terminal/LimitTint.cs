using System.Windows.Media;

namespace Aiko.App;

/// The quiet violet of an environment near the end of its limit (D-537, mock-lx2 of D-557): the
/// name on its tab, the frame of the terminal with its caption and the names of the folders take
/// their colours from these brushes, and Set fades all of them at once: the names to LimitSoft,
/// the frame to LimitLine. The sessions, their signs and their times keep their own colours. The
/// brushes stay when the list is drawn anew, so a folder drawn in the middle of a fade fades with
/// the rest.
sealed class LimitTint
{
    private readonly (SolidColorBrush Brush, Color Normal, Color Near)[] _all;
    private bool _near;

    public LimitTint()
    {
        Name = Make("InkColor", "LimitSoftColor", out var name);
        Folder = Make("QuietTextColor", "LimitSoftColor", out var folder);
        Line = Make("HairlineColor", "LimitLineColor", out var line);
        _all = [name, folder, line];
    }

    /// The name of the environment on its tab, and of the session over the terminal.
    public SolidColorBrush Name { get; }

    /// The name of a folder in the list.
    public SolidColorBrush Folder { get; }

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
