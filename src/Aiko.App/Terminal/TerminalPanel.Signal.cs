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
    /// The room around the text of the terminal; its scroll bar goes past it to the lines (TerminalSurface).
    internal static readonly Thickness TerminalPadding = new(8, 4, 8, 6);

    private readonly TitledFrame _terminalFrame = new() { Padding = TerminalPadding, Margin = new Thickness(Tokens.Get<double>("Space20"), Tokens.Get<double>("Space8"), Tokens.Get<double>("Space20"), 0) };
    private readonly TitledFrame _editorFrame = new() { Padding = new Thickness(0), Margin = new Thickness(Tokens.Get<double>("Space20"), Tokens.Get<double>("Space14"), Tokens.Get<double>("Space20"), 0) };
    private string? _frameLabels;

    private readonly LimitTint _tint = new();
    private readonly LimitGlitches _glitches = new();

    /// The window came on the screen or was minimized.
    public bool InView
    {
        get => _glitches.InView;
        set => _glitches.InView = value;
    }

    internal bool GlitchesRunForCheck => _glitches.Runs;

    private void ShowSignal(TerminalView view)
    {
        // As a limit runs out the frame, its title and the folders take the colour of the limit step by step (D-537, D-608, D-613).
        _terminalFrame.Line = _tint.Line;
        _tint.Set(view.LimitStep);
        _glitches.Set(view.LimitStep);
        var row = view.Groups.SelectMany(group => group.Rows).FirstOrDefault(candidate => candidate.Id == view.SessionId);
        ShowFrameLabels(view, row);
    }

    private void ShowFrameLabels(TerminalView view, SessionRow? row)
    {
        var line = view.OfficeLine;
        var key = string.Join('\n', view.SessionName, view.Shell ? "" : view.Program, row?.State, line?.Line, line?.Deck?.Color, line?.Deck?.Icon);
        if (key == _frameLabels)
        {
            return;
        }

        _frameLabels = key;
        // The title and the release beside it in the medium weight, as the mockups of the series.
        var title = Widgets.Text(view.SessionName ?? "", "TextSmall", "Ink", FontWeights.Medium);
        title.Foreground = _tint.Name;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        _glitches.Add(title, whole: true);
        _terminalFrame.Title = view.Shell ? title : WithAgent(title, view.Program);
        // The release or card the session works on, in its own colours also near the end of a
        // limit (D-497). The state is only the sign in the list (D-552).
        _terminalFrame.Aside = line is not null ? OfficeLineLabel(line) : null;
    }

    /// The name of the session and, quiet after it, the agent that runs it, so two agents side by
    /// side are told apart. When the line is short the name is cut and the agent stays whole.
    private static FrameworkElement WithAgent(TextBlock title, string agent)
    {
        var name = Widgets.Text(agent, "TextSmall", "QuietText", FontWeights.Normal);
        name.Margin = new Thickness(Tokens.Get<double>("Space6"), 0, 0, 0);
        var label = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(name, Dock.Right);
        label.Children.Add(name);
        label.Children.Add(title);
        return label;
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

        name.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            OfficeLineOpened?.Invoke();
        };

        // Criteria ticked of all (D-530); a release without criteria shows only its name.
        TextBlock? progress = null;
        if (line.Release is not null && line.All > 0)
        {
            progress = Widgets.Text(" · " + Aiko.Core.Office.ProgressWords.Of(line.Done, line.All), "TextSmall", "QuietText", FontWeights.Normal);
        }

        // The one icon button of a row: its square, its focus and the hover of every icon.
        var unlink = Widgets.IconAction("cross", Strings.OfficeUnlinkTip, () => OfficeLineUnlinked?.Invoke(), ActionSize.Row, tone: "QuietText");
        unlink.Margin = new Thickness(8, 0, 0, 0);
        unlink.VerticalAlignment = VerticalAlignment.Center;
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

    /// For the snapshot: the frame of the terminal with no real terminal in it, and the editor
    /// when asked, or the line to continue a stopped session. words stand in the place of the terminal.
    internal void ShowTerminalFramesForSnapshot(bool editor, UIElement? words = null)
    {
        if (words is not null)
        {
            _terminals.Children.Add(words);
        }

        _main.Children.Clear();
        _main.Children.Add(_terminalSide);
        _terminalSide.Visibility = Visibility.Visible;
        _editorFrame.Visibility = editor ? Visibility.Visible : Visibility.Collapsed;
        _stopped.Visibility = _view is { Stopped: true } ? Visibility.Visible : Visibility.Collapsed;
    }
}
