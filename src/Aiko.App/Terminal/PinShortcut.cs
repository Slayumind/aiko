using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The shortcut of a pin on the taskbar, and its icon (D-632). Windows 11 draws a pinned button from
/// the shortcut and reads it again when it hears of a change; which word it listens to depends on
/// where the pin came from (measured on build 26300, 2026-12-13): "changed" for a pin from the Start
/// menu, "renamed" for a pin made from the button of a window. The picture is on the button in 0.13
/// to 0.4 s. The icon cache goes by the name of the file, so a new picture needs a new file.
///
/// Explorer follows the shortcut when it is renamed, and Windows saves a shortcut by swapping files
/// through a temporary name. So a change is made in a copy, and the bytes are written into the file
/// where it stands.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
sealed record PinShortcut(string File, string? Target, bool FromButton)
{
    private const int Renamed = 0x1;
    private const int Updated = 0x2000;
    private const uint PathNow = 0x0005 | 0x1000;
    private const int ReadOnly = 0;
    private const int ReadWrite = 2;
    private const int LongestPath = 1024;
    private const int SharingViolation = unchecked((int)0x80070020);

    /// The file of the icon, or null when the shortcut has none or cannot be read.
    public string? Icon()
    {
        var link = (IShellLinkW)new ShellLink();
        var text = Marshal.AllocCoTaskMem(LongestPath * 2);
        try
        {
            Marshal.WriteInt16(text, 0);
            ((IPersistFile)link).Load(File, ReadOnly);
            link.GetIconLocation(text, LongestPath, out _);
            return Marshal.PtrToStringUni(text);
        }
        catch (Exception e) when (Refused(e))
        {
            return null;
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
            Marshal.FinalReleaseComObject(link);
        }
    }

    /// Puts an icon into the shortcut and tells the taskbar. False when the file cannot be written.
    public bool Put(string icon) => Change(copy =>
    {
        var link = (IShellLinkW)new ShellLink();
        try
        {
            ((IPersistFile)link).Load(copy, ReadWrite);
            link.SetIconLocation(icon, 0);
            ((IPersistFile)link).Save(copy, true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    });

    /// Gives the shortcut its app id back: an update by Velopack took it.
    public bool GiveId(string appId) => Change(copy => TaskbarPins.GiveId(copy, appId));

    /// Leads the taskbar back to the shortcut from a temporary name it followed (LostNames).
    public void FindAgain(ReadOnlySpan<byte> favorites)
    {
        foreach (var lost in TaskbarIdentity.LostNames(favorites, Path.GetFileName(File)))
        {
            SHChangeNotify(Renamed, PathNow, Path.Combine(Path.GetDirectoryName(File)!, lost), File);
        }
    }

    private bool Change(Action<string> change)
    {
        var copy = Path.Combine(Path.GetTempPath(), $"aiko-pin-{Guid.NewGuid():N}.lnk");
        try
        {
            System.IO.File.Copy(File, copy);
            change(copy);
            Write(System.IO.File.ReadAllBytes(copy));
            SHChangeNotify(FromButton ? Renamed : Updated, PathNow, File, File);
            return true;
        }
        catch (Exception e) when (Refused(e))
        {
            TerminalLog.PinNotChanged(e.HResult);
            return false;
        }
        finally
        {
            System.IO.File.Delete(copy);
        }
    }

    /// Explorer may be reading the last change at this moment, so a busy file is tried again.
    private void Write(byte[] shortcut)
    {
        for (var tries = 0; ; tries++)
        {
            try
            {
                using var file = new FileStream(File, FileMode.Open, FileAccess.Write, FileShare.Read);
                file.Write(shortcut);
                file.SetLength(shortcut.Length);
                return;
            }
            catch (IOException e) when (e.HResult == SharingViolation && tries < 5)
            {
                Thread.Sleep(30);
            }
        }
    }

    private static bool Refused(Exception e) => e is COMException or IOException or UnauthorizedAccessException;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHChangeNotify(int what, uint flags, string one, string two);

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
    private class ShellLink;

    /// The calls in the order of the interface; only the two about the icon are used.
    [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellLinkW
    {
        void GetPath(IntPtr file, int size, IntPtr data, uint flags);
        void GetIDList(out IntPtr list);
        void SetIDList(IntPtr list);
        void GetDescription(IntPtr name, int size);
        void SetDescription(IntPtr name);
        void GetWorkingDirectory(IntPtr folder, int size);
        void SetWorkingDirectory(IntPtr folder);
        void GetArguments(IntPtr arguments, int size);
        void SetArguments(IntPtr arguments);
        void GetHotkey(out short key);
        void SetHotkey(short key);
        void GetShowCmd(out int show);
        void SetShowCmd(int show);
        void GetIconLocation(IntPtr path, int size, out int index);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
    }
}
