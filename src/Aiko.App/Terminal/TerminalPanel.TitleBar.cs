using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The title bar and the left column of the window from two branches (D-595). The bar says «Aiko ·
/// branch» and keeps the search, the settings and the window buttons at the right. The column has
/// the pair of the branches at the top, Agents and Office; its middle is the list of agents of an
/// environment or the column of decks; at the bottom the pair of the environments, or Plan and
/// Dashboard in the Office.
sealed partial class TerminalPanel
{
    /// The column of the window and its parts, as in the mockup: 252 wide, chips 28 high in pairs
    /// with 8 between them and 12 by 16 around.
    private const double ChipHeight = 28;
    private const double ChipGap = 8;
    private static readonly Thickness PairRoom = new(16, 12, 16, 12);

    /// The card of limits opens when the mouse rests on an environment as long as a tip waits, and
    /// closes a moment after the mouse left both the chip and the card, so the way between them is free.
    private readonly DispatcherTimer _limitsOpen = new() { Interval = Motion.TipDelay };
    private readonly DispatcherTimer _limitsClose = new() { Interval = TimeSpan.FromMilliseconds(200) };

    /// The environment whose chip the mouse is on or came from, and the chips as drawn now: the pair
    /// is drawn anew on every event.
    private string? _limitsFor;
    private readonly Dictionary<string, FrameworkElement> _environmentChips = [];
    private readonly Dictionary<WindowBranch, FrameworkElement> _branchChips = [];
    private readonly Dictionary<OfficePage, FrameworkElement> _lensChips = [];

    /// The face of the Agents chip: it stays from one drawing to the next, so a new face fades in
    /// over the old one only when the most important state changed (D-595).
    private readonly Grid _face = new() { Width = (double)GlyphSize.Medium, Height = (double)GlyphSize.Medium };
    private AikoFace? _faceShown;
    private bool _faceDrawn;

    private void ShowBar(TerminalView view)
    {
        var branch = view.Office is null ? WindowBranch.Agents : WindowBranch.Office;
        _where.Text = " · " + BranchChips.Where(branch, ColumnFolded(view), branch == WindowBranch.Agents ? view.Environment : "");

        _environmentChips.Clear();
        _branchChips.Clear();
        _lensChips.Clear();
        _branchPair.Children.Clear();
        _bottomPair.Children.Clear();
        var agents = Total(view.Tabs);
        var others = view.Office is not null;
        Pair(_branchPair,
        [
            Chip(AgentsFace(agents, view), Strings.BranchAgents, !others, others ? BranchChips.Mark(agents) : null, null, false,
                Tip(Strings.BranchAgents, InputMap(Aiko.Core.Series.InputAction.Agents), others ? BranchChips.Row(agents) : ""), () => BranchPicked?.Invoke(WindowBranch.Agents), chip => _branchChips[WindowBranch.Agents] = chip),
            Chip(Glyph.Draw(BranchChips.OfficeIcon, GlyphSize.List, "QuietText"), Strings.Office, others, null, null, false,
                Tip(Strings.Office, InputMap(Aiko.Core.Series.InputAction.Office), ""), () => BranchPicked?.Invoke(WindowBranch.Office), chip => _branchChips[WindowBranch.Office] = chip),
        ]);

        if (others)
        {
            var lens = view.OfficeLens;
            Pair(_bottomPair,
            [
                Chip(Glyph.Draw("plan-list", GlyphSize.List, "QuietText"), Strings.OfficePlan, lens == OfficePage.Plan, null, null, false, null, () => SectionPicked?.Invoke(OfficePage.Plan), chip => _lensChips[OfficePage.Plan] = chip),
                Chip(Glyph.Draw("poll-vertical", GlyphSize.List, "QuietText"), Strings.OfficeDashboard, lens == OfficePage.Dashboard, null, null, false, null, () => SectionPicked?.Invoke(OfficePage.Dashboard), chip => _lensChips[OfficePage.Dashboard] = chip),
            ]);
        }
        else
        {
            Pair(_bottomPair, [.. view.Tabs.Select(tab => EnvironmentChip(tab))]);
        }

        _search.Visibility = SearchVisibility();
        // The open search is lit as a pressed segment, its magnifier in ink.
        var searching = view.Office == OfficePage.Search;
        _searchLit.Visibility = searching ? Visibility.Visible : Visibility.Collapsed;
        _searchMark.Brush = searching ? Tokens.Brush("Ink") : _searchInk;
        Dispatcher.BeginInvoke(Reanchor, DispatcherPriority.Loaded);
    }

    /// The branches of the window: a chip of the column or Ctrl+1 and Ctrl+2 (D-595).
    public event Action<WindowBranch>? BranchPicked;

    private static string InputMap(Aiko.Core.Series.InputAction action) => Aiko.Core.Series.InputMap.Key(action);

    /// «Агенты · Ctrl+1», and the full row of the states on its own line when there is one.
    private static string Tip(string name, string key, string row) =>
        string.Format(System.Globalization.CultureInfo.CurrentCulture, Strings.BranchTip, name, key) + (row.Length > 0 ? "\n" + row : "");

    /// All agents of both environments, for the face of the Agents chip and its mark.
    private static SessionCounts Total(IReadOnlyList<TabView> tabs) => new(
        tabs.Sum(tab => tab.Sessions.Working),
        tabs.Sum(tab => tab.Sessions.Waiting),
        tabs.Sum(tab => tab.Sessions.Done),
        tabs.Sum(tab => tab.Sessions.Stopped),
        null);

    /// The chibi of the most important state of all agents, or square-terminal without a persona
    /// (D-199). A new face fades in over the old one in 180 ms.
    private FrameworkElement AgentsFace(SessionCounts agents, TerminalView view)
    {
        var face = BranchChips.Face(agents, view.Tabs.Max(tab => (int?)tab.Limit?.Percent), view.Persona);
        (_face.Parent as Panel)?.Children.Remove(_face);
        if (_faceDrawn && face == _faceShown)
        {
            return _face;
        }

        UIElement picture = face is { } shown
            ? new Image { Source = FaceDrawing.For(shown, FaceGround.Dark, (double)GlyphSize.Medium), Width = (double)GlyphSize.Medium, Height = (double)GlyphSize.Medium }
            : Glyph.Draw(BranchChips.NoFaceIcon, GlyphSize.List, "QuietText");
        if (picture is FrameworkElement element)
        {
            element.HorizontalAlignment = HorizontalAlignment.Center;
            element.VerticalAlignment = VerticalAlignment.Center;
        }

        var old = _face.Children.OfType<UIElement>().ToList();
        _face.Children.Add(picture);
        if (_faceDrawn && Motion.IsOn)
        {
            picture.Opacity = 0;
            var fade = Motion.To(1, Motion.Expand, Motion.Standard);
            fade.Completed += (_, _) => old.ForEach(_face.Children.Remove);
            picture.BeginAnimation(OpacityProperty, fade);
        }
        else
        {
            old.ForEach(_face.Children.Remove);
        }

        _faceShown = face;
        _faceDrawn = true;
        return _face;
    }

    /// The chip of an environment: its name, its limit from 70 % (D-569), and on a chip that is not
    /// chosen the sign of its most important state with the count of all who wait. The mouse resting
    /// on it opens the card of its limits.
    private FrameworkElement EnvironmentChip(TabView tab)
    {
        var mark = tab.Selected ? null : BranchChips.Waiting(tab.Sessions);
        var percent = tab.Limit?.Percent;
        var chip = Chip(null, tab.Name, tab.Selected, mark, BranchChips.Percent(percent), BranchChips.Strong(percent),
            BranchChips.Row(tab.Sessions) is { Length: > 0 } row ? tab.Name + "\n" + row : tab.Name, () => TabPicked?.Invoke(tab.Name), element => _environmentChips[tab.Name] = element);
        chip.MouseEnter += (_, _) => HoverLimits(tab.Name);
        chip.MouseLeave += (_, _) =>
        {
            _limitsOpen.Stop();
            _limitsClose.Start();
        };
        return chip;
    }

    /// Chips side by side in equal columns with 8 between them.
    private static void Pair(Grid pair, IReadOnlyList<FrameworkElement> chips)
    {
        pair.ColumnDefinitions.Clear();
        for (var at = 0; at < chips.Count; at++)
        {
            if (at > 0)
            {
                pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(ChipGap) });
            }

            pair.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetColumn(chips[at], at * 2);
            pair.Children.Add(chips[at]);
        }
    }

    /// One chip (D-595): a thin frame of Hairline with the text Quiet; the chosen one has the frame
    /// and the text in Ink and no ground. An icon that is not chosen is half bright, whole again
    /// when the chip carries a mark. The mark is the sign in its colour and the number in Ink; the
    /// percent of a limit stands after the name, and a narrow chip drops it before the mark.
    private FrameworkElement Chip(FrameworkElement? icon, string word, bool chosen, ChipMark? mark, string? percent, bool strong, string? tip, Action click, Action<FrameworkElement> keep)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (icon is not null)
        {
            icon.Margin = new Thickness(0, 0, 6, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            icon.Opacity = chosen || mark is not null ? 1 : 0.5;
            if (chosen && icon is GlyphMark glyph)
            {
                glyph.Brush = Tokens.Brush("Ink");
            }

            row.Children.Add(icon);
        }

        var name = Text(word, "TextSmall", chosen ? "Ink" : "QuietText", FontWeights.Normal);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(name);
        TextBlock? limit = null;
        if (percent is not null)
        {
            limit = Text(percent, "TextSmall", strong ? "LimitStrong" : "LimitSoft", FontWeights.Normal);
            limit.Margin = new Thickness(8, 0, 0, 0);
            limit.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(limit);
        }

        FrameworkElement? sign = null;
        if (mark is not null)
        {
            var (marked, number) = SignMark.Counted(mark.Sign);
            number.Text = mark.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
            marked.Margin = new Thickness(6, 0, 0, 0);
            sign = marked;
            row.Children.Add(marked);
        }

        var chip = new PixelBorder
        {
            Height = ChipHeight,
            BorderThickness = new Thickness(1),
            BorderBrush = Tokens.Brush(chosen ? "Ink" : "Hairline"),
            Background = Brushes.Transparent,
            Padding = new Thickness(4, 0, 4, 0),
            Cursor = Cursors.Hand,
            Child = row,
            ToolTip = tip,
        };
        if (!chosen)
        {
            Hover.On(chip);
        }

        // In a narrow chip the percent goes first, then the mark (BranchChips.Fit).
        chip.SizeChanged += (_, _) =>
        {
            limit?.ClearValue(VisibilityProperty);
            sign?.ClearValue(VisibilityProperty);
            row.UpdateLayout();
            var room = chip.ActualWidth - chip.Padding.Left - chip.Padding.Right - 2;
            var fixedWidth = (icon?.ActualWidth ?? 0) + (icon?.Margin.Right ?? 0) + name.DesiredSize.Width;
            var fit = BranchChips.Fit(room, fixedWidth, sign is null ? 0 : sign.DesiredSize.Width + sign.Margin.Left, limit is null ? 0 : limit.DesiredSize.Width + limit.Margin.Left);
            if (limit is not null && !fit.Percent)
            {
                limit.Visibility = Visibility.Collapsed;
            }

            if (sign is not null && !fit.Mark)
            {
                sign.Visibility = Visibility.Collapsed;
            }
        };
        chip.MouseLeftButtonUp += (_, _) => click();
        keep(chip);
        return chip;
    }

    /// The search of the title bar (D-555) stands on every screen; only the first run has nothing
    /// to search.
    private Visibility SearchVisibility() => _firstRun ? Visibility.Collapsed : Visibility.Visible;

    /// The pair is drawn anew on every event, so an open card of limits would stay tied to a chip
    /// that is gone. It moves to the new chip of its environment instead.
    private void Reanchor()
    {
        if (!_limitsPopup.IsOpen)
        {
            return;
        }

        if (_limitsFor is { } name && _environmentChips.TryGetValue(name, out var chip))
        {
            Anchor(_limitsPopup, chip);
        }
        else
        {
            CloseLimits();
        }
    }

    private static void Anchor(Popup popup, FrameworkElement chip)
    {
        if (ReferenceEquals(popup.PlacementTarget, chip))
        {
            return;
        }

        popup.PlacementTarget = chip;

        // A new target alone does not move an open popup; a change of its offset makes it place
        // itself again.
        var offset = popup.HorizontalOffset;
        popup.HorizontalOffset = offset + 1;
        popup.HorizontalOffset = offset;
    }

    // ---- the card of limits ----

    private void WireLimitsCard()
    {
        _limitsOpen.Tick += (_, _) =>
        {
            _limitsOpen.Stop();
            OpenLimits();
        };
        _limitsClose.Tick += (_, _) =>
        {
            _limitsClose.Stop();
            var onChip = _limitsFor is { } name && _environmentChips.TryGetValue(name, out var chip) && chip.IsMouseOver;
            if (!onChip && _limitsPopup.Child?.IsMouseOver != true)
            {
                CloseLimits();
            }
        };
    }

    /// The mouse came on the chip of an environment: its card opens after a moment, or at once when
    /// the card of another one is open already.
    private void HoverLimits(string environment)
    {
        _limitsClose.Stop();
        var moved = _limitsFor != environment;
        _limitsFor = environment;
        if (_limitsPopup.IsOpen)
        {
            if (moved)
            {
                OpenLimits();
            }

            return;
        }

        _limitsOpen.Stop();
        _limitsOpen.Start();
    }

    private void OpenLimits()
    {
        if (_limitsFor is not { } name || !_environmentChips.TryGetValue(name, out var chip) || LimitsAsked?.Invoke(name) is not { } limits || _view is not { } view)
        {
            return;
        }

        var chosen = name == view.Environment;
        var signal = chosen ? SignalOf(view) : WindowSignal.Quiet;
        var card = LimitCard.Build(limits, LimitCard.WidthFor(ActualWidth - 24), signal, environment => SignInAsked?.Invoke(environment));
        card.LayoutTransform = PopupZoom.Of(this);
        card.Margin = OverChip;
        card.MouseLeave += (_, _) => _limitsClose.Start();
        card.MouseEnter += (_, _) => _limitsClose.Stop();
        _limitsPopup.PlacementTarget = chip;
        _limitsPopup.Child = card;
        if (!_limitsPopup.IsOpen)
        {
            Motion.OpenPopup(_limitsPopup, card, above: true);
        }
    }

    private void CloseLimits()
    {
        _limitsOpen.Stop();
        _limitsClose.Stop();
        _limitsPopup.IsOpen = false;
        _limitsPopup.Child = null;
    }

    /// For the checks: a chip of the column as drawn now.
    internal FrameworkElement? EnvironmentChipForCheck(string environment) => _environmentChips.GetValueOrDefault(environment);

    internal FrameworkElement? BranchChipForCheck(WindowBranch branch) => _branchChips.GetValueOrDefault(branch);

    internal FrameworkElement? LensChipForCheck(OfficePage page) => _lensChips.GetValueOrDefault(page);

    internal bool LimitsOpenForCheck => _limitsPopup.IsOpen;

    internal bool SearchShownForCheck => _search.Visibility == Visibility.Visible;

    internal bool SearchLitForCheck => _searchLit.Visibility == Visibility.Visible;

    /// The words after «Aiko» in the title bar, for the checks.
    internal string TitleForCheck => "Aiko" + _where.Text;

    /// The gear of the project's icon set, at 16 with the line of the window, as the search beside it.
    private static FrameworkElement GearIcon() => Glyph.Draw(Tokens.Get<Geometry>("GearPath"), GlyphSize.Medium, "Muted");
}
