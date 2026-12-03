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
    private readonly TitledFrame _terminalFrame = new() { Padding = new Thickness(8, 4, 8, 6), Margin = new Thickness(12, 8, 12, 0) };
    private readonly TitledFrame _editorFrame = new() { Padding = new Thickness(0), Margin = new Thickness(12, 10, 12, 0) };
    private string? _frameLabels;

    private static WindowSignal SignalOf(TerminalView view) => WindowSignals.Of(
        view.Groups.SelectMany(group => group.Rows).Select(row => row.State),
        view.Tabs.FirstOrDefault(tab => tab.Selected)?.Tone ?? LimitTone.Unknown);

    private void ShowSignal(TerminalView view)
    {
        var tab = view.Tabs.FirstOrDefault(candidate => candidate.Selected);
        var row = view.Groups.SelectMany(group => group.Rows).FirstOrDefault(candidate => candidate.Id == view.SessionId);
        ShowFrameLabels(view, row, SignalOf(view), tab?.Percent);
    }

    private void ShowFrameLabels(TerminalView view, SessionRow? row, WindowSignal signal, int? percent)
    {
        var limit = signal == WindowSignal.LimitNearEnd && row?.State != RowState.Waiting;
        var line = view.OfficeLine;
        var key = string.Join('\n', view.SessionName, row?.State, limit, percent, line?.Line, line?.Deck?.Color, line?.Deck?.Icon);
        if (key == _frameLabels)
        {
            return;
        }

        _frameLabels = key;
        var title = Widgets.Text(view.SessionName ?? "", "TextBody", "Ink", FontWeights.Normal);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.MaxWidth = 360;
        _terminalFrame.Title = title;
        // A limit near its end comes first; then the release or card the session works on, which
        // stands in place of the state mark the list already shows (D-497).
        _terminalFrame.Aside = limit
            ? StatusMark.Create(StatusLook.LimitNearEnd, string.Format(CultureInfo.CurrentCulture, Strings.TerminalLimitMark, percent ?? 0))
            : line is not null ? OfficeLineLabel(line)
            : row is null ? null : StatusMark.Of(row.State);
    }

    /// The release or lone card at the right of the terminal's top line: the deck icon, the name,
    /// for a release how many of its cards are done in quiet words, and a cross that unlinks the
    /// session. The name opens the window of the release or the card (D-497, D-498, D-515).
    private FrameworkElement OfficeLineLabel(OfficeLineView view)
    {
        var line = view.Line;
        var label = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = OfficeLook.DeckIcon(view.Deck, GlyphSize.Small);
        icon.Margin = new Thickness(0, 0, 6, 0);
        label.Children.Add(icon);

        var name = Widgets.Text(line.Name, "TextBody", "Ink", FontWeights.Normal);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.MaxWidth = 300;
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
        label.Children.Add(name);

        // Criteria ticked of all (D-530); a release without criteria shows only its name.
        if (line.Release is not null && line.All > 0)
        {
            var progress = Widgets.Text(" · " + string.Format(CultureInfo.CurrentCulture, Strings.OfficeOf, line.Done, line.All), "TextBody", "QuietText", FontWeights.Normal);
            label.Children.Add(progress);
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
        label.Children.Add(unlink);
        return label;
    }

    /// The name of the release or card at the terminal was clicked.
    public event Action? OfficeLineOpened;

    /// The cross of the release or card at the terminal was clicked.
    public event Action? OfficeLineUnlinked;

    /// For the snapshot: the frames of the terminal and the editor, with no real terminal in them.
    internal void ShowTerminalFramesForSnapshot()
    {
        _main.Children.Clear();
        _main.Children.Add(_terminalSide);
        _terminalSide.Visibility = Visibility.Visible;
        _editorFrame.Visibility = Visibility.Visible;
    }
}
