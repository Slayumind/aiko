using System.IO;
using System.Security.Cryptography;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// Keeps the pin of Aiko on the taskbar at the picture the button of the window would have: the
/// rings, a face in their place, the move between them (D-632). A shortcut is a file and Explorer
/// takes a moment to read it, so the pictures go from a thread of their own, the newest one first:
/// what came in between is skipped, and the last one always arrives.
///
/// The window closed, the pin has the icon of the program again. After a crash it keeps the last
/// picture until Aiko starts, and the start puts the icon back (RestAll).
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
sealed class PinPainter : IDisposable
{
    /// The pixels of the picture: the button is 24 units, so this is sharp up to 250 percent.
    public const int Size = 64;

    /// Explorer showed every one of ten changes at 150 ms.
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(150);

    /// The rings take a new picture with every percent, so old ones go.
    private const int KeptPictures = 60;

    private readonly object _lock = new();
    private PinShortcut? _pin;
    private byte[]? _next;
    private Task _work = Task.CompletedTask;
    private bool _working;

    /// A check has a button of its own: it neither changes the pins of the person nor depends on them
    /// (Aiko.Checks sets it).
    internal static bool Off { get; set; }

    private static string Pictures => ThisComputer.Folders.PinPicturesFolder;

    /// The pin the window stands on. Says whether Aiko can draw on it.
    public bool Take(string appId, string program)
    {
        var pin = Off ? null : TaskbarPins.Shortcut(appId, program);
        if (pin is not null && !TaskbarIdentity.MayDraw(pin.Icon(), pin.Target ?? program, Pictures))
        {
            pin = null;
        }

        pin?.FindAgain(TaskbarPins.Favorites());

        // The taskbar reads the shortcut again with every picture: with the id Velopack left in it, the
        // pin and the window could part into two buttons.
        if (pin is { FromButton: true } && TaskbarPins.ReadPin(pin.File)?.AppId != appId)
        {
            pin.GiveId(appId);
        }

        lock (_lock)
        {
            _pin = pin;
        }

        return pin is not null;
    }

    /// The pin is gone, or another button stands for the window.
    public void Leave()
    {
        lock (_lock)
        {
            _pin = null;
            _next = null;
        }
    }

    /// The newest picture, a PNG of Size pixels.
    public void Show(byte[] png)
    {
        lock (_lock)
        {
            if (_pin is null)
            {
                return;
            }

            _next = png;
            if (!_working)
            {
                _working = true;
                _work = Task.Run(Work);
            }
        }
    }

    /// The window is closed: the icon of the program comes back before Aiko may end.
    public void Dispose()
    {
        PinShortcut? pin;
        Task work;
        lock (_lock)
        {
            pin = _pin;
            work = _work;
            _pin = null;
            _next = null;
        }

        if (pin is not null)
        {
            work.Wait(TimeSpan.FromSeconds(1));
            Rest(pin);
        }
    }

    /// The icon of the program on every pin that still has a picture of Aiko: after a crash, at the
    /// start, and before Aiko is removed.
    public static void RestAll()
    {
        if (Off || !Directory.Exists(Pictures) || Environment.ProcessPath is not { } program)
        {
            return;
        }

        try
        {
            foreach (var appId in new[] { TaskbarIdentity.Own, TaskbarIdentity.Shortcut })
            {
                if (TaskbarPins.Shortcut(appId, program) is { } pin && pin.Icon()?.StartsWith(Pictures, StringComparison.OrdinalIgnoreCase) == true)
                {
                    Rest(pin);
                }
            }

            Directory.Delete(Pictures, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            TerminalLog.PinNotChanged(e.HResult);
        }
    }

    private static void Rest(PinShortcut pin) => pin.Put(pin.Target ?? Environment.ProcessPath ?? "");

    private async Task Work()
    {
        while (true)
        {
            PinShortcut pin;
            byte[] png;
            lock (_lock)
            {
                if (_pin is null || _next is null)
                {
                    _working = false;
                    return;
                }

                (pin, png, _next) = (_pin, _next, null);
            }

            try
            {
                pin.Put(Save(png));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                TerminalLog.PinNotChanged(e.HResult);
            }

            await Task.Delay(Pace).ConfigureAwait(false);
        }
    }

    /// The picture as an icon file named by what is in it: the same picture is the same file.
    private static string Save(byte[] png)
    {
        var folder = Directory.CreateDirectory(Pictures);
        var file = Path.Combine(folder.FullName, Convert.ToHexStringLower(SHA256.HashData(png))[..16] + ".ico");
        if (File.Exists(file))
        {
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow);
            return file;
        }

        using (var icon = new BinaryWriter(File.Create(file)))
        {
            icon.Write((short)0);
            icon.Write((short)1);
            icon.Write((short)1);
            icon.Write((byte)Size);
            icon.Write((byte)Size);
            icon.Write((short)0);
            icon.Write((short)1);
            icon.Write((short)32);
            icon.Write(png.Length);
            icon.Write(22);
            icon.Write(png);
        }

        foreach (var old in folder.GetFiles("*.ico").OrderByDescending(f => f.LastWriteTimeUtc).Skip(KeptPictures))
        {
            old.Delete();
        }

        return file;
    }
}
