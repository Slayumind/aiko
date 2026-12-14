using System.IO;
using System.Runtime.InteropServices;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// The shortcut of a pin made from the button of the window, after Velopack installed over it: it
/// writes the id of its own shortcut into every shortcut of the program (2026-12-14). The shortcut
/// here is a real file in the home of the test.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public class PinAfterUpdateTests
{
    private static readonly string Program = Path.Combine(Environment.SystemDirectory, "notepad.exe");

    [Fact]
    public void The_window_draws_on_its_pin_and_gives_the_id_back() => Window.Run(() =>
    {
        using var home = new TestHome();
        var file = Pin(TaskbarIdentity.Shortcut);
        using (var painter = new PinPainter())
        {
            Assert.True(painter.Take(TaskbarIdentity.Own, Program));
            Assert.Equal(TaskbarIdentity.Own, TaskbarPins.ReadPin(file)?.AppId);

            painter.Show([1, 2, 3]);
            Assert.True(SpinWait.SpinUntil(() => Icon(file)?.EndsWith(".ico", StringComparison.Ordinal) == true, TimeSpan.FromSeconds(5)));
        }

        Assert.Equal(Program, Icon(file), ignoreCase: true);
        Assert.Equal(TaskbarIdentity.Own, TaskbarPins.ReadPin(file)?.AppId);
    });

    /// Explorer follows a file that is renamed. A save that swaps the file through a temporary name once
    /// left the button looking at a name that was gone, and no picture came to it (2026-12-14).
    [Fact]
    public void The_shortcut_is_written_in_its_place_and_never_swapped() => Window.Run(() =>
    {
        using var home = new TestHome();
        var file = Pin(TaskbarIdentity.Shortcut);
        var moved = new System.Collections.Concurrent.ConcurrentQueue<string>();
        using var watch = new FileSystemWatcher(Path.GetDirectoryName(file)!) { NotifyFilter = NotifyFilters.FileName };
        watch.Renamed += (_, e) => moved.Enqueue($"{e.OldName} -> {e.Name}");
        watch.Created += (_, e) => moved.Enqueue($"new {e.Name}");
        watch.Deleted += (_, e) => moved.Enqueue($"gone {e.Name}");
        watch.EnableRaisingEvents = true;

        using (var painter = new PinPainter())
        {
            Assert.True(painter.Take(TaskbarIdentity.Own, Program));
            painter.Show([1, 2, 3]);
            Assert.True(SpinWait.SpinUntil(() => Icon(file)?.EndsWith(".ico", StringComparison.Ordinal) == true, TimeSpan.FromSeconds(5)));
        }

        Thread.Sleep(300);
        Assert.Empty(moved);
    });

    [Fact]
    public void The_shortcut_of_another_app_stays_as_it_is() => Window.Run(() =>
    {
        using var home = new TestHome();
        var file = Pin("Other.App");
        using var painter = new PinPainter();

        Assert.False(painter.Take(TaskbarIdentity.Own, Program));
        Assert.Equal("Other.App", TaskbarPins.ReadPin(file)?.AppId);
    });

    private static string? Icon(string file) => new PinShortcut(file, Program, FromButton: true).Icon();

    private static string Pin(string appId)
    {
        var folder = Directory.CreateDirectory(Path.Combine(ThisComputer.Roaming, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\ImplicitAppShortcuts\0123456789abcdef"));
        var file = Path.Combine(folder.FullName, "Aiko.lnk");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        var link = shell.CreateShortcut(file);
        link.TargetPath = Program;
        link.Save();
        Marshal.FinalReleaseComObject(link);
        Marshal.FinalReleaseComObject(shell);
        TaskbarPins.GiveId(file, appId);
        return file;
    }
}
