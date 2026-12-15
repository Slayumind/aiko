using System.Text.RegularExpressions;

namespace Aiko.Core.Terminal;

/// The pin of Aiko on the taskbar, and whether the picture of Aiko reaches it (D-418, D-632).
public enum PinPicture
{
    /// Not pinned: Windows draws the button from the window.
    None,

    /// Pinned, and Aiko puts its picture into the shortcut of the pin.
    Live,

    /// Pinned, with no shortcut Aiko may change: Windows draws its own picture of the pin.
    Fixed,
}

/// What the middle of the taskbar button of the terminal window shows (D-418).
public enum ButtonCentre
{
    /// The rings of the tray, live.
    Rings,

    /// The face of Aiko in place of the rings.
    Face,

    /// The picture of the pin, where Aiko cannot change it.
    Pinned,
}

/// What the corner of the button shows. Windows draws the corner over a pinned button too.
public enum ButtonCorner
{
    None,

    /// The sign of the sessions (D-409).
    Badge,

    /// The face of Aiko, while the middle is the picture of the pin.
    Face,
}

/// The picture of the taskbar button: the middle and the corner (D-418). Rows: spec/cases/taskbar-button.
public sealed record ButtonLook(ButtonCentre Centre, ButtonCorner Corner)
{
    /// face: a face is shown now. badge: the sign of the sessions. A face takes the middle when it
    /// can; on a pin Aiko cannot change it takes the corner for its two seconds, and the sign comes
    /// back after it.
    public static ButtonLook For(PinPicture pin, bool face, BadgeKind badge)
    {
        var sign = badge == BadgeKind.None ? ButtonCorner.None : ButtonCorner.Badge;
        if (pin == PinPicture.Fixed)
        {
            return new ButtonLook(ButtonCentre.Pinned, face ? ButtonCorner.Face : sign);
        }

        return new ButtonLook(face ? ButtonCentre.Face : ButtonCentre.Rings, sign);
    }
}

/// One pin on the taskbar, as Windows keeps it in its shortcut: the app id and the program it starts.
/// Either can be missing.
public sealed record TaskbarPin(string? AppId, string? Target);

/// Which app id the terminal window takes (D-418). Windows 11 draws a taskbar button from the
/// Start menu shortcut of the program when the window has its id, and from the window only when
/// the window has an id no shortcut has. So the window takes an id of its own, unless Aiko is
/// pinned by its Start menu shortcut: then it takes the id of the shortcut and stands on that pin,
/// and there is one button, not two. The id is always set, so the window can move from one to the
/// other while it is open.
public static class TaskbarIdentity
{
    /// The id of the terminal window. A pin made from its button carries this id.
    public const string Own = "Slayumind.Aiko.Terminal";

    /// The id Velopack gives the Start menu shortcut of Aiko.
    public static string Shortcut => $"velopack.{AikoFolders.InstallFolderName}";

    /// program: the full path of the running Aiko.
    public static (string AppId, bool Pinned) Choose(IEnumerable<TaskbarPin> pins, string program)
    {
        var all = pins.ToList();
        if (all.Any(pin => Same(pin.AppId, Own)))
        {
            return (Own, true);
        }

        if (all.Any(pin => Same(pin.AppId, Shortcut) || (pin.AppId is null && Same(pin.Target, program))))
        {
            return (Shortcut, true);
        }

        return (Own, false);
    }

    /// Whether a window with this id stands on the pin of the shortcut. A pin made from the button
    /// carries the own id only until an update: Velopack then writes the id of its own shortcut into
    /// every shortcut of the program (2026-12-14). The caller looks among pins of the button only.
    public static bool StandsOn(TaskbarPin pin, string appId, string program) =>
        pin.AppId is null
            ? Same(pin.Target, program)
            : Same(pin.AppId, appId) || (appId == Own && Same(pin.AppId, Shortcut) && Same(pin.Target, program));

    /// Whether Aiko may change the icon a shortcut has now: none, the one of the program, or a
    /// picture Aiko put there. An icon the person chose by hand stays.
    public static bool MayDraw(string? icon, string program, string pictures) =>
        string.IsNullOrEmpty(icon) || Same(icon, program) || icon.StartsWith(pictures + "\\", StringComparison.OrdinalIgnoreCase);

    /// Whether the list of pins Windows keeps in the registry (Taskband, Favorites) has a pin made
    /// from the button of the window. Such a pin has no shortcut in the folder of pins; the list
    /// names it by the own id, in UTF-16, and drops it when it is unpinned (2026-11-13).
    public static bool ListsOwnPin(ReadOnlySpan<byte> favorites) =>
        favorites.IndexOf(System.Text.Encoding.Unicode.GetBytes(Own)) >= 0;

    /// The temporary names under which the taskbar lost a shortcut. A save that swaps the file through
    /// one, as Windows and Velopack do, can take the pin along: the list of pins then names a file that
    /// is gone, and the button never changes again (2026-12-14). The text in the list stands at even and
    /// at odd bytes.
    public static IReadOnlyList<string> LostNames(ReadOnlySpan<byte> favorites, string shortcut)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var start = 0; start < Math.Min(2, favorites.Length); start++)
        {
            var text = System.Text.Encoding.Unicode.GetString(favorites[start..]);
            foreach (Match name in Regex.Matches(text, Regex.Escape(shortcut) + @"~RF[0-9a-f]+\.TMP", RegexOptions.IgnoreCase))
            {
                names.Add(name.Value);
            }
        }

        return [.. names];
    }

    private static bool Same(string? one, string other) =>
        one is not null && string.Equals(one, other, StringComparison.OrdinalIgnoreCase);
}
