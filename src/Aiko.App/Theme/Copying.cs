using System.Runtime.InteropServices;
using System.Windows;

namespace Aiko.App;

/// The one way to put text on the clipboard. Another program may hold it for a moment: that is a
/// refusal, never an exception, and the caller answers the person by the result, «скопировано» or
/// Strings.CopyFailed, in the same place (D-609). Six places copied each in their own way, and
/// four of them said nothing when it failed.
static class Copying
{
    public static bool Text(string text)
    {
        try
        {
            Clipboard.SetText(text);
            return true;
        }
        catch (Exception failed) when (failed is COMException or ExternalException)
        {
            Log.Write($"could not copy: {failed.GetType().Name}");
            return false;
        }
    }
}
