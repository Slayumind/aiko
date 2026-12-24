using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using Aiko.Core.Series;
using Aiko.Core.Terminal;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The list of sessions (D-557): the folders, and in each row the state sign at the left, the name
/// and the time at the right. The chosen row has the ground of the list from edge to edge.
sealed partial class TerminalPanel
{
    /// The room left of the column of signs, so the sign stands under the name of the folder: 20 as
    /// every row of the column (D-595).
    private const double RowLeft = 18;

    /// The room right of the time of a row.
    private const double RowRight = 16;

    private void ShowList(TerminalView view)
    {
        // While a name is being changed the list stands still: a new list would take the field
        // away from under the keys. Another environment ends the change first: its list must come.
        if (_renaming is not null)
        {
            if (view.Environment == _renamingIn)
            {
                // Not drawn now: the next view must draw the list, even if it is the same.
                _partsGate.Forget();
                return;
            }

            _finishRename?.Invoke(true);
        }

        // A row being dragged stands still too: the list comes when it is let go.
        if (_drag.Dragging)
        {
            _partsGate.Forget();
            return;
        }

        // The question of closing belongs to the chosen session: another choice takes it back.
        if (_closing is not null && (_closing != view.SessionId || view.Main != MainView.Terminal))
        {
            DropQuestion(focusBack: false);
        }

        _rows.Children.Clear();
        _drag.Clear();
        _renameStarts.Clear();
        _rowNames.Clear();
        foreach (var group in view.Groups)
        {
            _rows.Children.Add(GroupHeader(group));
            foreach (var row in group.Rows)
            {
                _rows.Children.Add(Row(row, group.Folder, row.Id == view.SessionId && view.Main == MainView.Terminal, view.Now));
            }
        }

        // The list is the middle of the left column in the branch of the agents (D-595).
        _listHolder.Content = _rows;
    }

    /// The folder of a group, and on hover three quiet buttons: a command line in this folder
    /// (D-350), the folder in Explorer (D-408), and at the edge the plus of a session. The names of
    /// the agents open over the place of the other two, so the name of the folder keeps its own.
    /// A folder of the environment with no open session stays, so there is a place to start one.
    private UIElement GroupHeader(RowGroup group)
    {
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Opacity = 0 };
        var plus = new AgentPlus(_view?.Agents ?? [AgentCatalog.Claude], agent => GroupCreateAsked?.Invoke(group.Folder, SessionKind.Agent, agent));
        plus.IsKeyboardFocusWithinChanged += (_, _) => Hover.Fade(buttons, on: plus.IsKeyboardFocusWithin);
        var beside = new StackPanel { Orientation = Orientation.Horizontal };
        plus.Changed += (open, covers) =>
        {
            beside.Visibility = covers ? Visibility.Collapsed : Visibility.Visible;
            _openPlus = open ? group.Folder : _openPlus == group.Folder ? null : _openPlus;
        };
        buttons.Children.Add(beside);
        buttons.Children.Add(plus);
        foreach (var (icon, tip, click) in new (UIElement, string, Action<Button>)[]
        {
            (Marks.Prompt(), Strings.TerminalGroupNewShell, _ => GroupCreateAsked?.Invoke(group.Folder, SessionKind.Shell, null)),
            (Glyph.Draw("folder-open", GlyphSize.Small, "Muted"), Strings.TerminalGroupOpenFolder, button => OpenFolder(button, group.Folder)),
        })
        {
            var button = Icon(icon);
            button.ToolTip = tip;
            button.Click += (_, _) => click(button);
            // The keyboard reaches them too: a button in focus is shown.
            button.GotKeyboardFocus += (_, _) => Hover.Fade(buttons, on: true);
            button.LostKeyboardFocus += (_, _) => Hover.Fade(buttons, on: false);
            beside.Children.Add(button);
        }

        if (_openPlus == group.Folder)
        {
            plus.KeepOpen();
        }

        var header = new DockPanel { Margin = new Thickness(Tokens.Get<double>("Space20"), Tokens.Get<double>("Space12"), Tokens.Get<double>("Space12"), Tokens.Get<double>("Space4")), Background = Brushes.Transparent, ToolTip = group.Folder };

        // The buttons take no height: the name keeps the rhythm of the column (D-595).
        buttons.Margin = new Thickness(0, -6, 0, -6);
        DockPanel.SetDock(buttons, Dock.Right);
        header.Children.Add(buttons);
        // The name of a folder is quiet; near the end of a limit it takes the colour of the limit (D-537, D-613).
        var name = Text(group.Name, "TextTiny", "QuietText", FontWeights.Normal);
        name.Foreground = _tint.Folder;
        _glitches.Add(name);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.Margin = new Thickness(0, 0, 8, 0);
        header.Children.Add(name);
        _kept.Keep(header, buttons, "group:" + group.Folder, () => !buttons.IsKeyboardFocusWithin);
        return header;
    }

    /// Opens the folder of a group in Explorer. When the folder is gone from the disk, nothing
    /// opens: the button says so in its tooltip until the mouse leaves it.
    private void OpenFolder(Button button, string folder)
    {
        if (FolderOpenAsked?.Invoke(folder) != false)
        {
            return;
        }

        var gone = new ToolTip { Content = Strings.TerminalFolderGone, PlacementTarget = button };
        button.ToolTip = gone;
        gone.IsOpen = true;
        button.MouseLeave += (_, _) =>
        {
            gone.IsOpen = false;
            button.ToolTip = Strings.TerminalGroupOpenFolder;
        };
    }

    /// What the mouse was over in the list when it was drawn last (KeptLight).
    private readonly KeptLight _kept = new();

    /// The folder whose plus is open into the names of the agents: a list drawn anew keeps it open.
    private string? _openPlus;

    /// For the snapshot: the buttons of the first group shown, and the hover of its first button.
    internal void ShowGroupHoverForSnapshot()
    {
        if (_rows.Children.OfType<DockPanel>().FirstOrDefault() is { } header
            && header.Children[0] is StackPanel { Children: [.., AgentPlus plus] } buttons)
        {
            buttons.Opacity = 1;
            plus.Open(true);
            plus.Children[0].RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
        }
    }

    private UIElement Row(SessionRow row, string folder, bool selected, DateTimeOffset now)
    {
        var asking = row.Id == _closing && _closeFill is not null;
        var (line, name) = RowLine(row, now, selected, asking);
        _renameStarts.Add((row.Id, () => Rename(row, line, name)));
        _rowNames.Add(row.Name);

        // A double click on the name changes it in place (LibreChat, Open WebUI).
        name.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ClickCount == 2)
            {
                e.Handled = true;
                Rename(row, line, name);
            }
        };

        // Under the mouse the name grows brighter; only the chosen row has a ground.
        var hover = Hover.Light();
        var face = new Grid();
        face.Children.Add(hover);
        if (asking)
        {
            // The row asks «close?» in red, and the hold of Space fills it from the left (D-557).
            (VisualTreeHelper.GetParent(_closeFill!) as Panel)?.Children.Remove(_closeFill);
            face.Children.Add(_closeFill!);
        }

        // A row of the column is 26 high, as the decks of the Office beside it (D-595).
        face.Children.Add(new Border { MinHeight = 26, Padding = new Thickness(RowLeft, 4, RowRight, 4), Child = line });
        if (!asking)
        {
            Hover.Brighten(face, hover);
        }

        var back = new Border
        {
            Background = asking ? HoldFill.AskingGround : selected ? Tokens.Brush("Raised") : Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = face,
            // What the session did last, when the hook said it: the row has one line (D-557).
            ToolTip = row.Line.Length > 0 ? row.Line : null,
        };
        _kept.Keep(back, hover, "row:" + row.Id);
        _drag.Watch(back, row.Id, folder, () => RowLine(row, now, selected: false, asking: false).Line);
        back.MouseLeftButtonUp += (_, _) =>
        {
            // The click that lets a dragged row go opens nothing.
            if (_drag.Swallows)
            {
                return;
            }

            RowPicked?.Invoke(row.Id);
        };
        return back;
    }

    /// One line of a row: the sign of its state in the column of signs, the name, and at the right
    /// the time it waits for the person or sleeps, quiet (D-552, D-557). A row that asks to close is
    /// red, and its question stands in place of the time.
    private (DockPanel Line, TextBlock Name) RowLine(SessionRow row, DateTimeOffset now, bool selected, bool asking)
    {
        var line = new DockPanel();
        var sign = SessionRows.Sign(row) is { } state ? SignMark.Create(state) : new TextBlock { Width = SignMark.ColumnWidth };
        sign.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(sign, Dock.Left);
        line.Children.Add(sign);

        var tone = selected ? "Ink" : SessionRows.Quiet(row.State) ? "QuietText" : "Muted";

        // At the right: the question of closing, or the time and the sign of an agent that is not
        // the one of the environment, the sign in the tone of the name.
        var right = asking ? SessionRows.CloseQuestion(row.State)
            : SessionRows.Time(row, now.ToUnixTimeSeconds()) is { } time ? SessionRows.TimeText(time) : "";
        var agent = asking || row.Agent.Length == 0 ? null : AgentSign.Named(row.Agent);
        if (right.Length > 0 || agent is not null)
        {
            var aside = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(Tokens.Get<double>("Space10"), 0, 0, 0) };
            if (right.Length > 0)
            {
                var words = Text(right, "TextSmall", "QuietText", FontWeights.Normal);
                words.VerticalAlignment = VerticalAlignment.Center;
                aside.Children.Add(words);
            }

            if (agent is not null)
            {
                FrameworkElement mark = AgentSign.Draw(agent.Id, tone) is { } drawn ? drawn : Text(agent.Name, "TextSmall", "QuietText", FontWeights.Normal);
                mark.VerticalAlignment = VerticalAlignment.Center;
                mark.ToolTip = agent.Name;
                mark.Margin = new Thickness(right.Length > 0 ? Tokens.Get<double>("Space6") : 0, 0, 0, 0);
                aside.Children.Add(mark);
            }

            DockPanel.SetDock(aside, Dock.Right);
            line.Children.Add(aside);
        }

        var name = Text(row.Name, "TextBody", tone, FontWeights.Normal);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.Margin = new Thickness(6, 0, 0, 0);
        line.Children.Add(name);
        // Near the end of a limit the names glitch (D-614); the chosen one keeps no broken letter.
        _glitches.Add(name, whole: selected);

        if (asking)
        {
            foreach (var text in line.Children.OfType<TextBlock>().Concat(line.Children.OfType<StackPanel>().SelectMany(side => side.Children.OfType<TextBlock>())))
            {
                text.Foreground = Tokens.Brush("Destructive");
            }
        }

        return (line, name);
    }

    // ---- the question of closing (D-557) ----

    /// The session whose row asks «close?» now, and the red fill of its hold. The list is drawn
    /// anew on every change of a session, so both are kept here and the new row takes them.
    private string? _closing;
    private HoldFill? _closeFill;

    /// Ctrl+Shift+W or the red pair: the row of the chosen session turns red and asks. Only Space
    /// held for half a second (D-589), or the mouse held on the red pair, closes it; the keys come to the
    /// window for that, away from the terminal.
    public void AskClose()
    {
        if (_view is not { SessionId: { } id, Main: MainView.Terminal } view || _renaming is not null || _closing == id)
        {
            return;
        }

        _closing = id;
        // A closed session can be found again: one second is enough (D-561).
        _closeFill = new HoldFill();
        _closeFill.Confirmed += () => Close(id);
        OpenQuestion.Take(_closeFill);
        ShowList(view);
        ShowKeys(view);
        Dispatcher.BeginInvoke(() => Keyboard.Focus(_sessionKeys), System.Windows.Threading.DispatcherPriority.Input);
    }

    /// Esc or "Esc keep": the session stays and the row is plain again.
    private void DropQuestion(bool focusBack)
    {
        if (_closing is null)
        {
            return;
        }

        _closeFill?.Release();
        EndQuestion();
        if (_view is { } view)
        {
            ShowList(view);
            ShowKeys(view);
        }

        if (focusBack)
        {
            KeysBackAsked?.Invoke();
        }
    }

    private void Close(string id)
    {
        EndQuestion();
        RowClosed?.Invoke(id);
    }

    private void EndQuestion()
    {
        if (_closeFill is { } fill)
        {
            OpenQuestion.Leave(fill);
        }

        _closing = null;
        _closeFill = null;
    }

    /// While a row asks, Space down starts the hold and Space up ends it; Esc takes the question
    /// back. Repeats of a held Space change nothing.
    private void QuestionKeyDown(object sender, KeyEventArgs e)
    {
        if (_closing is null || _closeFill is not { } fill)
        {
            return;
        }

        if (InputKeys.IsKey(e.Key, InputAction.Hold))
        {
            e.Handled = true;
            fill.Press();
        }
        else if (InputKeys.IsKey(e.Key, InputAction.Back))
        {
            e.Handled = true;
            DropQuestion(focusBack: true);
        }
    }

    private void QuestionKeyUp(object sender, KeyEventArgs e)
    {
        if (InputKeys.IsKey(e.Key, InputAction.Hold) && _closeFill is { } fill)
        {
            e.Handled = true;
            fill.Release();
        }
    }

    /// The keys of the window go to the question of a row while it waits. False when no row asks.
    public bool FocusQuestion()
    {
        if (_closing is null || _closeFill is not { IsVisible: true })
        {
            return false;
        }

        Keyboard.Focus(_sessionKeys);
        return true;
    }

    /// The keys left while a row asks. The question stays until it is answered: the keys come back to
    /// it from another part of the window, and wait with it while another program is in front. A row
    /// that is out of sight asks nobody, so its question goes.
    private void QuestionLostKeys()
    {
        if (_closing is null)
        {
            return;
        }

        var window = System.Windows.Window.GetWindow(this);
        if (OpenQuestion.Holds(window))
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (window is { IsActive: true } && OpenQuestion.Holds(window))
                {
                    FocusQuestion();
                }
            }, System.Windows.Threading.DispatcherPriority.Input);
        }
        else if (_closeFill is { Hold.Holding: false })
        {
            DropQuestion(focusBack: false);
        }
    }

    /// For the snapshot: the chosen row asks «close?», its hold filled this far. Takes effect at once.
    internal void AskCloseForSnapshot(double held)
    {
        AskClose();
        if (_closeFill is { } fill && held > 0)
        {
            fill.RenderTransform = new ScaleTransform(held, 1);
        }
    }

    // ---- the name ----

    /// F2 or the pair "F2 rename": the name of the chosen session becomes a field in its row. A
    /// second F2 while the name changes does nothing, so the half name is not saved. A list folded
    /// away (Ctrl+B) or closed under its tab in a narrow window comes out first, so the field can
    /// take the keys.
    public void StartRename() => StartRename(listShown: false);

    private void StartRename(bool listShown)
    {
        if (_renaming is not null || _closing is not null)
        {
            return;
        }

        if (!listShown && ListHidden)
        {
            ShowHiddenList();

            // After the window has given the keys back to the terminal on the unfold.
            Dispatcher.BeginInvoke(() => StartRename(listShown: true), System.Windows.Threading.DispatcherPriority.Background);
            return;
        }

        if (_renameStarts.FirstOrDefault(start => start.Id == _view?.SessionId).Start is { } start)
        {
            start();
        }
    }

    private bool ListHidden => _view is { } view && ColumnFolded(view);

    private void ShowHiddenList() => KeyAsked?.Invoke(SessionKeyAction.ToggleList);

    /// The name becomes a field with all of it selected: Enter or leaving the field keeps the new
    /// name, Esc keeps the old one. An empty name changes nothing (TerminalSessions.Rename).
    private void Rename(SessionRow row, DockPanel line, TextBlock name)
    {
        var field = new TextBox { Text = row.Name, MaxLength = 100 };
        Field(field);
        field.Padding = new Thickness(0, 1, 0, 1);
        // The field takes the whole row: the time at the right steps aside while the name changes.
        foreach (var other in line.Children.OfType<UIElement>().Skip(1).ToList())
        {
            line.Children.Remove(other);
        }

        // The field runs over the right room of the row to the edge of the list, so the whole name
        // shows with the thin caret after it, as in the input of the terminal.
        field.CaretIndex = field.Text.Length;
        field.Margin = new Thickness(2, -2, 1 - RowRight, -2);
        line.Children.Add(field);
        _renaming = row.Id;
        _renamingIn = _view?.Environment;
        _renameField = field;

        // The list stands still until the change ends, so every way it can end is caught: Enter,
        // Esc, the field losing the keys, the field leaving the window, a click away from it (a pill
        // or a row takes no keys, so the field would keep them), another environment, and a field
        // that never got the keys at all. Missing one froze the list for good.
        var done = false;
        void Finish(bool keep)
        {
            if (done)
            {
                return;
            }

            done = true;
            _renaming = null;
            _renamingIn = null;
            _renameField = null;
            _finishRename = null;
            if (keep && field.Text.Trim() != row.Name)
            {
                RowRenamed?.Invoke(row.Id, field.Text);
            }
            else if (_view is { } view)
            {
                ShowList(view);
                ShowKeys(view);
            }
        }

        field.PreviewKeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Open) || InputKeys.IsKey(e.Key, InputAction.Back))
            {
                e.Handled = true;
                Finish(keep: InputKeys.IsKey(e.Key, InputAction.Open));
            }
        };
        field.LostKeyboardFocus += (_, _) => Finish(keep: true);
        field.Unloaded += (_, _) => Finish(keep: true);
        _finishRename = Finish;
        if (_view is { } shown)
        {
            ShowKeys(shown);
        }

        Dispatcher.BeginInvoke(() =>
        {
            if (done)
            {
                return;
            }

            if (!field.Focus())
            {
                Finish(keep: false);
                return;
            }

            field.SelectAll();
        }, System.Windows.Threading.DispatcherPriority.Input);
    }

    /// The environment, the field and the way to end a change of a name while one goes on.
    private string? _renamingIn;
    private TextBox? _renameField;
    private Action<bool>? _finishRename;

    /// A press anywhere but the field ends a change of a name and keeps the new one. The pairs
    /// "Enter save" and "Esc cancel" end it themselves.
    private void EndRenameOnPressAway(object sender, MouseButtonEventArgs e)
    {
        if (_renameField is not { } field || e.OriginalSource is not DependencyObject source)
        {
            return;
        }

        for (DependencyObject? at = source; at is not null; at = at is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(at) : LogicalTreeHelper.GetParent(at))
        {
            if (ReferenceEquals(at, field) || ReferenceEquals(at, _sessionKeys))
            {
                return;
            }
        }

        _finishRename?.Invoke(true);
    }

    /// For --try-rename: starts a change of the name of the first row, as a double click would.
    internal bool StartRenameForCheck()
    {
        if (_renameStarts.Count == 0)
        {
            return false;
        }

        _renameStarts[0].Start();
        return true;
    }

    /// For --try-rename: the names in the list now, in order.
    internal IReadOnlyList<string> RowNamesForCheck => [.. _rowNames];

    /// How each row of the list starts a change of its name, and its name, in the order of the list.
    private readonly List<(string Id, Action Start)> _renameStarts = [];
    private readonly List<string> _rowNames = [];

    internal bool RenamingForCheck => _renaming is not null;

    /// For --try-rename: the first row of the list, and how lit its hover is now.
    internal FrameworkElement? FirstRowForCheck => _rows.Children.OfType<Border>().FirstOrDefault();

    internal double FirstRowLightForCheck =>
        FirstRowForCheck is Border { Child: Grid { Children: [Border light, ..] } } ? light.Opacity : -1;

    /// For --try-rename: the field of a change of a name has the keys, so leaving it ends the change.
    internal bool RenameFieldFocusedForCheck => _renameField?.IsKeyboardFocused == true;

    /// For --try-rename: types into the field of a change of a name.
    internal void TypeInRenameForCheck(string text)
    {
        if (_renameField is { } field)
        {
            field.Text = text;
        }
    }

    /// For --try-row-close: the session whose row asks now, and how full its hold is.
    internal string? ClosingForCheck => _closing;

    internal double HoldForCheck => _closeFill?.Hold.Progress ?? 0;

    // ---- the width of the list (D-560) ----

    /// The list of agents in its scroll, the middle of the column while the agents are shown.
    private readonly ScrollViewer _listHolder = new()
    {
        Background = Brushes.Transparent,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Focusable = false,
        Padding = new Thickness(0, 0, 0, 8),
    };

    /// The widths of the side panels of the window; the host gives the one it keeps in terminal.json.
    public PaneMemory Panes { get; set; } = new();

    /// The line of the list was let go far to the left: the list folds away, as Ctrl+B does.
    public event Action? ListFoldAsked;

    /// The width of the list in this window: the one the person gave it, kept by the rule.
    private double ListWidth => PaneWidths.Shown(Pane.Sessions, Panes.Saved(Pane.Sessions), ActualWidth);

    /// The window changed its width or the list got its default back: the list stands at its width.
    private void ShowListWidth()
    {
        if (_view is not { } view || ColumnFolded(view))
        {
            return;
        }

        var width = ListWidth;
        _columnInner.Width = width;
        _listSlide.To(width, slide: false);
    }

    private void DragList(double width, bool dropped)
    {
        var drop = PaneWidths.Dropped(width, ActualWidth);
        if (!dropped)
        {
            if (!drop.Folded)
            {
                _columnInner.Width = drop.Width;
            }

            _listSlide.To(drop.Width, slide: false);
            return;
        }

        if (drop.Folded)
        {
            ListFoldAsked?.Invoke();
            return;
        }

        Panes.Save(Pane.Sessions, drop.Width);
        ShowListWidth();
    }
}
