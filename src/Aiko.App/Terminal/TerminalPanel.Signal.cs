using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The state of the chosen environment in the window: the frame of the terminal names it with a
/// sign and a word, and in the open header the card of the environment has its colour (D-452).
sealed partial class TerminalPanel
{
    private readonly TitledFrame _terminalFrame = new() { Padding = new Thickness(8, 4, 8, 6), Margin = new Thickness(20, 8, 20, 0) };
    private readonly TitledFrame _editorFrame = new() { Padding = new Thickness(0), Margin = new Thickness(20, 14, 20, 0) };
    private string? _frameLabels;

    private readonly LimitTint _tint = new();

    private static WindowSignal SignalOf(TerminalView view) => WindowSignals.Of(
        view.Groups.SelectMany(group => group.Rows).Select(row => row.State));

    private void ShowSignal(TerminalView view)
    {
        // Near the end of a limit the frame, its title and the list turn quiet violet (D-537).
        _terminalFrame.Line = _tint.Line;
        _tint.Set(view.NearLimit);
        var row = view.Groups.SelectMany(group => group.Rows).FirstOrDefault(candidate => candidate.Id == view.SessionId);
        ShowFrameLabels(view, row);
    }

    private void ShowFrameLabels(TerminalView view, SessionRow? row)
    {
        var line = view.OfficeLine;
        var key = string.Join('\n', view.SessionName, row?.State, line?.Line, line?.Deck?.Color, line?.Deck?.Icon);
        if (key == _frameLabels)
        {
            return;
        }

        _frameLabels = key;
        // The title and the release beside it in the medium weight, as the mockups of the series.
        var title = Widgets.Text(view.SessionName ?? "", "TextSmall", "Ink", FontWeights.Medium);
        title.Foreground = _tint.Name;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        _terminalFrame.Title = title;
        // The release or card the session works on, in its own colours also near the end of a
        // limit (D-497). The state is only the sign in the list (D-552).
        _terminalFrame.Aside = line is not null ? OfficeLineLabel(line) : null;
    }

    /// The release or lone card at the right of the terminal's top line: the deck icon, the name,
    /// for a release how many of its cards are done in quiet words, and a cross that unlinks the
    /// session. The name opens the window of the release or the card (D-497, D-498, D-515).
    private FrameworkElement OfficeLineLabel(OfficeLineView view)
    {
        var line = view.Line;
        // A dock, not a stack: when the frame gives it less than its width, the name is cut and the
        // icon, the count and the cross stay whole.
        var label = new DockPanel();
        var icon = OfficeLook.DeckIcon(view.Deck, GlyphSize.Small);
        icon.Margin = new Thickness(0, 0, 6, 0);
        DockPanel.SetDock(icon, Dock.Left);
        label.Children.Add(icon);

        var name = Widgets.Text(line.Name, "TextSmall", "Ink", FontWeights.Medium);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.Cursor = Cursors.Hand;
        name.ToolTip = line.Release is not null
            ? string.Format(CultureInfo.CurrentCulture, Strings.OfficeOpenRelease, line.Name)
            : Strings.OfficeOpenCardTip;
        name.MouseEnter += (_, _) => name.TextDecorations = TextDecorations.Underline;
        name.MouseLeave += (_, _) => name.TextDecorations = null;
        name.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            OfficeLineOpened?.Invoke();
        };

        // Criteria ticked of all (D-530); a release without criteria shows only its name.
        TextBlock? progress = null;
        if (line.Release is not null && line.All > 0)
        {
            progress = Widgets.Text(" · " + string.Format(CultureInfo.CurrentCulture, Strings.OfficeOf, line.Done, line.All), "TextSmall", "QuietText", FontWeights.Normal);
        }

        // The cross turns Ink under the mouse with the fade of every hover.
        var ink = new System.Windows.Media.SolidColorBrush(Tokens.Colour("QuietTextColor"));
        var cross = Glyph.Draw("cross", GlyphSize.Small, ink);
        var unlink = new Border { Child = cross, Background = System.Windows.Media.Brushes.Transparent, Padding = new Thickness(8, 0, 0, 0), Cursor = Cursors.Hand, ToolTip = Strings.OfficeUnlinkTip, VerticalAlignment = VerticalAlignment.Center };
        unlink.MouseEnter += (_, _) => ink.BeginAnimation(System.Windows.Media.SolidColorBrush.ColorProperty, Motion.To(Tokens.Colour("InkColor"), Motion.Or0(Motion.Hover)));
        unlink.MouseLeave += (_, _) => ink.BeginAnimation(System.Windows.Media.SolidColorBrush.ColorProperty, Motion.To(Tokens.Colour("QuietTextColor"), Motion.Or0(Motion.Hover)));
        unlink.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            OfficeLineUnlinked?.Invoke();
        };
        DockPanel.SetDock(unlink, Dock.Right);
        label.Children.Add(unlink);
        if (progress is not null)
        {
            DockPanel.SetDock(progress, Dock.Right);
            label.Children.Add(progress);
        }

        // The name goes last: it fills what is left and is cut first.
        label.Children.Add(name);
        return label;
    }

    /// The name of the release or card at the terminal was clicked.
    public event Action? OfficeLineOpened;

    /// The cross of the release or card at the terminal was clicked.
    public event Action? OfficeLineUnlinked;

    /// For the snapshot: the frame of the terminal with no real terminal in it, the keys of the
    /// input under it, and the editor when asked.
    internal void ShowTerminalFramesForSnapshot(bool editor)
    {
        _main.Children.Clear();
        _main.Children.Add(_terminalSide);
        _terminalSide.Visibility = Visibility.Visible;
        _editorFrame.Visibility = editor ? Visibility.Visible : Visibility.Collapsed;
        _inputKeys.Visibility = Visibility.Visible;
    }
}
