using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The limits of one environment for its card: the words of the card of limits (Block, null while
/// nothing is read yet) and whether it asks Anthropic itself.
sealed record LimitCardView(string Environment, EnvironmentBlock? Block, bool Direct);

/// The card of limits that opens over the tab of an environment under the mouse (D-535): the name and
/// what the environment does, one line per limit, and who it is. It took the place of the open
/// header under the title bar (D-373, D-376).
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
static class LimitCard
{
    /// The card, and the least it shrinks to in a narrow window.
    public const double Width = 460;
    public const double MinWidth = 300;

    /// Under this width the card names its limit windows short ("5 h", "wk", "Fable"), so the bars
    /// keep a length that can be read.
    private const double CompactBelow = 440;
    private const double Padding = 12;
    private const double RowHeight = 24;

    /// The bars grow from zero a moment after the card comes in.
    private static readonly TimeSpan BarsAfter = TimeSpan.FromMilliseconds(120);
    private static readonly Duration BarGrow = new(TimeSpan.FromMilliseconds(480));

    /// The width of the card in a room of this width: whole when it fits, never under the minimum.
    public static double WidthFor(double room) => Math.Clamp(room, MinWidth, Width);

    /// signal is the state of the chosen environment; another one passes Quiet, and its card says
    /// only what its own card of limits says.
    public static FrameworkElement Build(LimitCardView card, double width, WindowSignal signal, Action<string> signIn)
    {
        var compact = width < CompactBelow;
        var stack = new StackPanel();
        // The names, resets and tone words of the rows share their widths, so the bars line up.
        Grid.SetIsSharedSizeScope(stack, true);
        stack.Children.Add(Head(card, signIn, signal));

        if (card.Block is { } block)
        {
            var rows = new StackPanel { Margin = new Thickness(0, 4, 0, 0) };
            if (block.Rows.Count == 0)
            {
                var note = Widgets.Text(block.Note, "TextSmall", "Muted", FontWeights.Normal);
                note.TextWrapping = TextWrapping.Wrap;
                note.Margin = new Thickness(0, 4, 0, 0);
                rows.Children.Add(note);
            }

            foreach (var row in block.Rows)
            {
                rows.Children.Add(Row(row, compact));
            }

            stack.Children.Add(rows);
            stack.Children.Add(Profile(card, block));
        }

        return new FloatingPanel { Width = width, Child = new Border { Padding = new Thickness(Padding), Child = stack } };
    }

    /// The name, and at the right end what the environment does, or "Sign in" when its account is
    /// not connected.
    private static FrameworkElement Head(LimitCardView card, Action<string> signIn, WindowSignal signal)
    {
        var head = new DockPanel { Height = 20, LastChildFill = true };
        if (card.Block is { NeedsSignIn: true })
        {
            var link = Widgets.Text(Strings.SignIn, "TextTiny", "Ink", FontWeights.Normal);
            link.TextDecorations = TextDecorations.Underline;
            link.Cursor = System.Windows.Input.Cursors.Hand;
            link.ToolTip = Strings.StateSignInNeeded;
            link.VerticalAlignment = VerticalAlignment.Center;
            link.Margin = new Thickness(12, 0, 0, 0);
            link.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                signIn(card.Environment);
            };
            DockPanel.SetDock(link, Dock.Right);
            head.Children.Add(link);
        }

        if (card.Block is { } block && HeadState(block, signal) is { } state)
        {
            state.Margin = new Thickness(12, 0, 0, 0);
            state.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(state, Dock.Right);
            head.Children.Add(state);
        }

        var name = Widgets.Text(card.Environment, "TextBody", "Ink", FontWeights.Medium);
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.VerticalAlignment = VerticalAlignment.Center;
        head.Children.Add(name);
        return head;
    }

    /// The sign of a session state and its one word, from the table of StateSigns (D-580).
    private static FrameworkElement Said(Aiko.Core.Terminal.TerminalActivity activity)
    {
        var sign = Aiko.Core.Series.StateSigns.OfSession(activity);
        return SignMark.WithWord(sign, Aiko.Core.Series.StateSigns.Word(sign));
    }

    /// The state as a sign and a word: a question first, then a stopped session, then whether it
    /// works (D-452). The limit is in the rows under it, so the head does not repeat it (D-537).
    private static FrameworkElement? HeadState(EnvironmentBlock block, WindowSignal signal)
    {
        switch (signal)
        {
            case WindowSignal.Waiting:
                return Said(Aiko.Core.Terminal.TerminalActivity.Waiting);
            case WindowSignal.Stopped:
                return Said(Aiko.Core.Terminal.TerminalActivity.Exited);
            case WindowSignal.Working when !block.ShowsHalo:
                return Said(Aiko.Core.Terminal.TerminalActivity.Working);
        }

        return block.ShowsHalo
            ? SignMark.WithWord(Aiko.Core.Series.StateSigns.OfSession(block.StateDot == StateDot.Filled && block.StateIsBright ? Aiko.Core.Terminal.TerminalActivity.Working : null), block.State)
            : null;
    }

    /// "Session · 5 hours ━━━━━━──── 42%  1h 6m  running low": one line of 24 px per limit.
    private static FrameworkElement Row(LimitRow row, bool compact)
    {
        var grid = new Grid { Height = RowHeight };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, SharedSizeGroup = "LimitName" });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        // The countdown and the tone word have places of their own in every state, so the bar keeps
        // its length when the time gets shorter or a limit starts to run low.
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = CountdownReserve(), SharedSizeGroup = "LimitReset" });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = ToneReserve(), SharedSizeGroup = "LimitTone" });

        var name = Widgets.Text(compact ? row.ShortName : row.Name, "TextSmall", "Muted", FontWeights.Normal);
        name.VerticalAlignment = VerticalAlignment.Center;
        name.Margin = new Thickness(0, 0, 12, 0);
        grid.Children.Add(name);

        var track = Bar(row.Fill, Tokens.ToneBrush(row.Tone));
        track.Margin = new Thickness(0, 0, 8, 0);
        Grid.SetColumn(track, 1);
        grid.Children.Add(track);

        var percent = Widgets.Mono(row.Percent, "Ink");
        percent.Foreground = Tokens.ToneBrush(row.Tone);
        percent.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(percent, 2);
        grid.Children.Add(percent);

        var resets = Widgets.Mono(row.Countdown, "Muted");
        resets.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(resets, 3);
        grid.Children.Add(resets);

        // Only the word of a tone ("running low"), in its colour.
        if (row.Pace.Length > 0 && row.PaceTakesTone)
        {
            var tone = Widgets.Text(row.Pace, "TextSmall", "Muted", FontWeights.Normal);
            tone.Foreground = Tokens.ToneBrush(row.Tone);
            tone.Margin = new Thickness(8, 0, 0, 0);
            Grid.SetColumn(tone, 4);
            grid.Children.Add(tone);
        }

        return grid;
    }

    /// A bar of a limit: it fills from the left edge to its value as the card comes in.
    private static LimitBar Bar(int percent, Brush tone)
    {
        var value = percent / 100.0;
        var bar = new LimitBar { Value = Motion.IsOn ? 0 : value, Fill = tone, VerticalAlignment = VerticalAlignment.Center };
        if (Motion.IsOn)
        {
            bar.BeginAnimation(LimitBar.ValueProperty, new DoubleAnimation(value, BarGrow) { BeginTime = BarsAfter, EasingFunction = Motion.Standard });
        }

        return bar;
    }

    /// "Max 5x · direct mode off · updated at 12:04": the plan of the account, the way the limits
    /// are read, and how fresh they are.
    private static FrameworkElement Profile(LimitCardView card, EnvironmentBlock block)
    {
        var parts = new List<string>();
        if (block.Plan.Length > 0)
        {
            parts.Add(block.Plan);
        }

        // The name of the environment is in the head of the card already.
        parts.Add(card.Direct ? Strings.TerminalDirectOn : Strings.TerminalDirectOff);

        // How fresh the numbers are (D-399).
        if (block.Rows.Count > 0)
        {
            parts.Add(block.Updated);
        }

        var line = Widgets.Text(string.Join(" · ", parts), "TextSmall", "Muted", FontWeights.Normal);
        line.Margin = new Thickness(0, 8, 0, 0);
        line.TextTrimming = TextTrimming.CharacterEllipsis;
        return line;
    }

    /// The place of the tone word: the word of "running low" in the current language, and the gap
    /// before it.
    private static double ToneReserve() =>
        Math.Ceiling(TextWidth(Strings.CardToneCaution, Tokens.Mono, Tokens.Get<double>("TextSmall"))) + 8;

    /// The place of the countdown: the longest time it can show, and the gap before it.
    private static double CountdownReserve()
    {
        var family = Tokens.Mono;
        var size = Tokens.Get<double>("TextTiny");
        var longest = new[]
        {
            string.Format(CultureInfo.CurrentCulture, Strings.SpanDaysHours, 6, 23),
            string.Format(CultureInfo.CurrentCulture, Strings.SpanHoursMinutes, 23, 59),
        }.Max(time => TextWidth(time, family, size));
        return Math.Ceiling(longest) + 12;
    }

    private static double TextWidth(string text, FontFamily family, double size) =>
        new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            size,
            Brushes.Black,
            1.0).WidthIncludingTrailingWhitespace;
}
