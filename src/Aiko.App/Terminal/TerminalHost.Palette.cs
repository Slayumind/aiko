using System.Diagnostics;
using System.IO;
using System.Windows;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The quick pick of a folder for a new session (D-350).
sealed partial class TerminalHost
{
    /// The quick pick of a folder for a new session (D-350): the folders of the environment, the
    /// latest used first, and the folder dialog as the last line. Enter starts Claude Code there,
    /// Ctrl+Enter a command line.
    private void PickFolderQuickly()
    {
        var environment = _model.Environment;
        var palette = new PaletteView(Strings.TerminalPickFolderHint, Strings.TerminalPickFolderKeys, query =>
        [
            new PaletteGroup("", [.. FolderPick.Find(_sessions, environment, query)
                .Select(hit => new PaletteRow(hit.Folder, hit.Name, hit.Parent, []))]),
            new PaletteGroup("", [new PaletteRow(OtherFolder, [new TextPart(Strings.TerminalPickOtherFolder, false)], "", [], Quiet: true)]),
        ]);
        palette.Closed += _panel.ClosePalette;
        palette.Picked += (folder, control) =>
        {
            _panel.ClosePalette();
            var kind = control ? SessionKind.Shell : SessionKind.Claude;
            if (folder != OtherFolder)
            {
                StartIn(folder, kind);
            }
            else if (PickFolder(_model.Session(_sessions)?.Folder) is { } picked)
            {
                StartIn(picked, kind);
            }
        };
        _panel.ShowPalette(palette);
    }
}
