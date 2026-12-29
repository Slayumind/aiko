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

    /// The chips as drawn now: the pairs are drawn anew on every event.
    private readonly Dictionary<string, FrameworkElement> _environmentChips = [];
    private readonly Dictionary<WindowBranch, FrameworkElement> _branchChips = [];
    private readonly Dictionary<OfficePage, FrameworkElement> _lensChips = [];

    /// The face of the Agents chip: it stays from one drawing to the next, so a new face fades in
    /// over the old one only when the most important state changed (D-595).
    private readonly Grid _face = new() { Width = (double)GlyphSize.Medium, Height = (double)GlyphSize.Medium };
    private FaceView _chibi = new();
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
            Chip(AgentsFace(agents, view), Strings.BranchAgents, !others, BranchChips.Mark(agents), null, LimitStep.Plain,
                Tip(Strings.BranchAgents, InputMap(Aiko.Core.Series.InputAction.Agents), BranchChips.Row(agents)), () => BranchPicked?.Invoke(WindowBranch.Agents), chip => _branchChips[WindowBranch.Agents] = chip),
            Chip(Glyph.Draw(BranchChips.OfficeIcon, GlyphSize.List, "QuietText"), Strings.Office, others, null, null, LimitStep.Plain,
                Tip(Strings.Office, InputMap(Aiko.Core.Series.InputAction.Office), ""), () => BranchPicked?.Invoke(WindowBranch.Office), chip => _branchChips[WindowBranch.Office] = chip),
        ]);

        if (others)
        {
            var lens = view.OfficeLens;
            Pair(_bottomPair,
            [
                Chip(Glyph.Draw("plan-list", GlyphSize.List, "QuietText"), Strings.OfficePlan, lens == OfficePage.Plan, null, null, LimitStep.Plain, null, () => SectionPicked?.Invoke(OfficePage.Plan), chip => _lensChips[OfficePage.Plan] = chip),
                Chip(Glyph.Draw("poll-vertical", GlyphSize.List, "QuietText"), Strings.OfficeDashboard, lens == OfficePage.Dashboard, null, null, LimitStep.Plain, null, () => SectionPicked?.Invoke(OfficePage.Dashboard), chip => _lensChips[OfficePage.Dashboard] = chip),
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
    /// (D-199). One face turns to another as on the tray icon; the chibi and the sign fade over each other.
    private FrameworkElement AgentsFace(SessionCounts agents, TerminalView view)
    {
        var face = BranchChips.Face(agents, [.. view.Tabs.Select(tab => tab.Room)], [.. view.Tabs.Select(tab => tab.Limit?.Percent)], view.Persona);
        (_face.Parent as Panel)?.Children.Remove(_face);
        if (_faceDrawn && face == _faceShown)
        {
            return _face;
        }

        if (face is { } next && _faceShown is not null)
        {
            _chibi.Show(next);
            _faceShown = next;
            return _face;
        }

        UIElement picture;
        if (face is { } first)
        {
            _chibi = new FaceView { Width = (double)GlyphSize.Medium, Height = (double)GlyphSize.Medium };
            _chibi.Show(first, animate: false);
            picture = _chibi;
        }
        else
        {
            picture = Glyph.Draw(BranchChips.NoFaceIcon, GlyphSize.List, "QuietText");
        }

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
            var fade = Motion.To(1, Motion.Screen, Motion.Standard);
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

    /// The chip of an environment: its name, its limit from 50 % (D-597), and on a chip that is not
    /// chosen the mark of its agents by the rule of the Agents chip (D-600). The percent is
    /// all it says of the limit: no card opens over it. The tip has the full row of the agents only
    /// when somebody is there; the name alone the chip says itself.
    private FrameworkElement EnvironmentChip(TabView tab)
    {
        var mark = tab.Selected ? null : BranchChips.Mark(tab.Sessions);
        var percent = tab.Limit?.Percent;
        return Chip(null, tab.Name, tab.Selected, mark, BranchChips.Percent(percent), BranchChips.Tone(percent),
            BranchChips.Row(tab.Sessions) is { Length: > 0 } row ? row : null, () => TabPicked?.Invoke(tab.Name), element => _environmentChips[tab.Name] = element, tab.Limit?.Agent ?? "");
    }

    /// Chips side by side with 8 between them: equal columns, or by what they hold when a content
    /// does not fit in an equal one (BranchChips.Shares). The pair weighs again when it changes width.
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

        Weigh(pair);
    }

    private static void Weigh(Grid pair)
    {
        var chips = pair.Children.OfType<PixelBorder>().ToList();
        if (pair.ActualWidth <= 0 || chips.Count == 0)
        {
            return;
        }

        // A chip is weighed with all it holds: a percent the last fit hid would never come back.
        var needs = chips.Select(chip =>
        {
            foreach (UIElement part in ((Panel)chip.Child).Children)
            {
                part.ClearValue(VisibilityProperty);
            }

            chip.Child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return chip.Child.DesiredSize.Width + chip.Padding.Left + chip.Padding.Right + 2;
        }).ToList();
        var chosen = chips.FindIndex(chip => chip.Tag is ChipFit { Chosen: true });
        var shares = BranchChips.Shares(pair.ActualWidth - (ChipGap * (chips.Count - 1)), needs, chosen);
        for (var at = 0; at < chips.Count; at++)
        {
            pair.ColumnDefinitions[at * 2].Width = new GridLength(shares[at], GridUnitType.Star);
        }

        pair.UpdateLayout();
        chips.ForEach(chip => (chip.Tag as ChipFit)?.Refit());
    }

    /// One chip (D-595): a thin frame of Hairline with the text Quiet; the chosen one has the frame
    /// and the text in Ink and no ground. A glyph takes the tone of its text; the face of the persona
    /// is a picture and keeps its colours. The mark is the sign in its colour and the number in Ink; the
    /// percent of a limit stands after the name, and a narrow chip drops it before the mark.
    private FrameworkElement Chip(FrameworkElement? icon, string word, bool chosen, ChipMark? mark, string? percent, LimitStep tone, string? tip, Action click, Action<FrameworkElement> keep, string agent = "")
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        if (icon is not null)
        {
            icon.Margin = new Thickness(0, 0, 6, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            // The face of the agents chip is a panel that holds either the picture or a glyph.
            var glyphs = icon is Panel holder ? holder.Children.OfType<GlyphMark>() : icon is GlyphMark one ? [one] : [];
            foreach (var glyph in glyphs)
            {
                glyph.Brush = Tokens.Brush(chosen ? "Ink" : "QuietText");
            }

            row.Children.Add(icon);
        }

        var name = Text(word, "TextSmall", chosen ? "Ink" : "QuietText", FontWeights.Normal);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        row.Children.Add(name);
        TextBlock? limit = null;
        FrameworkElement? who = null;
        if (percent is not null)
        {
            who = AgentSign.Draw(agent, LimitSteps.Token(tone));
            if (who is not null)
            {
                who.Margin = new Thickness(6, 0, -2, 0);
                row.Children.Add(who);
            }

            limit = Text(percent, "TextSmall", LimitSteps.Token(tone), FontWeights.Normal);
            limit.Margin = new Thickness(who is null ? 8 : 6, 0, 0, 0);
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

        // In a narrow chip the sign of the agent goes first, then the percent, then the mark (BranchChips.Fit). The pair runs
        // the fit again after it weighs the chips, as their width may stay the same.
        void Refit()
        {
            who?.ClearValue(VisibilityProperty);
            limit?.ClearValue(VisibilityProperty);
            sign?.ClearValue(VisibilityProperty);
            row.UpdateLayout();
            var room = chip.ActualWidth - chip.Padding.Left - chip.Padding.Right - 2;
            var fixedWidth = (icon?.ActualWidth ?? 0) + (icon?.Margin.Right ?? 0) + name.DesiredSize.Width;
            // DesiredSize holds the margin of an element already.
            var fit = BranchChips.Fit(room, fixedWidth, sign?.DesiredSize.Width ?? 0, limit?.DesiredSize.Width ?? 0, who?.DesiredSize.Width ?? 0);
            if (who is not null && !fit.Agent)
            {
                who.Visibility = Visibility.Collapsed;
            }

            if (limit is not null && !fit.Percent)
            {
                limit.Visibility = Visibility.Collapsed;
            }

            if (sign is not null && !fit.Mark)
            {
                sign.Visibility = Visibility.Collapsed;
            }
        }

        chip.Tag = new ChipFit(Refit, chosen);
        chip.SizeChanged += (_, _) => Refit();
        chip.MouseLeftButtonUp += (_, _) => click();
        keep(chip);
        return chip;
    }

    /// What a pair knows of its chip: how to fit it again, and whether it is the chosen one.
    private sealed record ChipFit(Action Refit, bool Chosen);

    /// The search of the title bar (D-555) stands on every screen; only the first run has nothing
    /// to search.
    private Visibility SearchVisibility() => _firstRun ? Visibility.Collapsed : Visibility.Visible;

    /// For the checks: a chip of the column as drawn now.
    internal FrameworkElement? EnvironmentChipForCheck(string environment) => _environmentChips.GetValueOrDefault(environment);

    internal FrameworkElement? BranchChipForCheck(WindowBranch branch) => _branchChips.GetValueOrDefault(branch);

    internal FrameworkElement? LensChipForCheck(OfficePage page) => _lensChips.GetValueOrDefault(page);

    internal bool SearchShownForCheck => _search.Visibility == Visibility.Visible;

    internal bool SearchLitForCheck => _searchLit.Visibility == Visibility.Visible;

    /// The words after «Aiko» in the title bar, for the checks.
    internal string TitleForCheck => "Aiko" + _where.Text;

    /// The gear of the project's icon set, at 16 with the line of the window, as the search beside it.
    private static FrameworkElement GearIcon() => Glyph.Draw(Tokens.Get<Geometry>("GearPath"), GlyphSize.Medium, "Muted");
}
