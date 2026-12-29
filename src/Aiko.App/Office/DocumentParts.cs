using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// The parts of the card and release windows (mock-cw2, mock-rw2): lines of the small type at the
/// line height of the mockups, properties as «key value» pairs, the head of a section with its count,
/// a ticked line with its sign, and the flat bar of a checklist. All words are 12 px; the steps
/// between parts are those of the mockup.
static class DocumentParts
{
    /// The line height of the windows: 1.45 of the type, as on the mockups.
    public static double LineFactor => Tokens.Get<double>("LineShare");

    /// The column of the keys of the properties, 6 characters, and the room after it.
    public const double KeyColumn = 72;
    public const double KeyGap = 10;

    /// The room between the sign of a ticked line and its words.
    public const double SignGap = 6;

    /// A text of the small type at the line height of the windows, wrapped.
    public static TextBlock Line(string text, string tone, string size = "TextSmall")
    {
        var line = Widgets.Text(text, size, tone, FontWeights.Normal);
        line.TextWrapping = TextWrapping.Wrap;
        line.LineHeight = Tokens.Get<double>(size) * LineFactor;
        line.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        line.VerticalAlignment = VerticalAlignment.Top;
        return line;
    }

    /// «Готово в 16:20 · Что изменилось: …»: the lead in its tone, the words that follow in ink
    /// (mock-judge).
    public static TextBlock Said(string lead, string tone, string words)
    {
        var line = Line("", tone);
        line.Inlines.Add(new Run(lead));
        line.Inlines.Add(new Run(words) { Foreground = Tokens.Brush("Ink") });
        return line;
    }

    /// A field of a paragraph, the description or the goal: the line height of the windows, and
    /// as wide as the checklist under it, so both wrap at one edge (mock-cw2).
    public static void Paragraph(TextBox field)
    {
        field.SetValue(TextBlock.LineHeightProperty, field.FontSize * LineFactor);
        field.SetValue(TextBlock.LineStackingStrategyProperty, LineStackingStrategy.BlockLineHeight);
    }

    /// The title of a card or a release: the line height of the mockups, 1.45 of its type.
    public static void Title(TextBox field)
    {
        field.SetValue(TextBlock.LineHeightProperty, field.FontSize * LineFactor);
        field.SetValue(TextBlock.LineStackingStrategyProperty, LineStackingStrategy.BlockLineHeight);
    }

    /// The title of a card or a release as a head of the set in its own case (Keyline .kx-head
    /// is-plain is-small). The field stays under the head and takes the click and the keys: while it
    /// has the keyboard, or nothing is written yet, the field shows and the head goes.
    public static FrameworkElement Headed(FrameworkElement shown, TextBox field)
    {
        var head = new Head { Plain = true, Small = true, IsHitTestVisible = false };
        var place = new Grid();
        place.Children.Add(shown);
        place.Children.Add(head);
        void Show()
        {
            var editing = field.IsKeyboardFocusWithin || field.Text.Trim().Length == 0;
            head.Text = field.Text;
            head.Visibility = editing ? Visibility.Collapsed : Visibility.Visible;
            shown.Opacity = editing ? 1 : 0;
        }

        field.TextChanged += (_, _) => Show();
        field.IsKeyboardFocusWithinChanged += (_, _) => Show();
        Show();
        return place;
    }

    /// A line that grows brighter under the mouse and does something on a click: the deck, the
    /// release, a card of a release.
    public static TextBlock Link(string text, string tone, Action click)
    {
        var line = Line(text, tone);
        Clickable(line, tone, click);
        return line;
    }

    /// Words of a card with the names in them that lead somewhere (D-644): a name is ink among the
    /// words, its tip says what it is, and a click opens it and does nothing to the line it stands in.
    public static TextBlock Linked(IReadOnlyList<TextPiece> pieces, string tone, Action<CardLink> open)
    {
        var line = Line("", tone);
        foreach (var piece in pieces)
        {
            line.Inlines.Add(piece.Link is { } link ? Name(piece.Text, link, open) : new Run(piece.Text));
        }

        return line;
    }

    private static Run Name(string text, CardLink link, Action<CardLink> open)
    {
        var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush("Ink")).Color);
        var name = new Run(text) { Foreground = ink, Cursor = Cursors.Hand, ToolTip = link.Title };
        name.MouseEnter += (_, _) => Fade("Positive");
        name.MouseLeave += (_, _) => Fade("Ink");
        name.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            open(link);
        };
        return name;

        void Fade(string to) =>
            ink.BeginAnimation(SolidColorBrush.ColorProperty, Motion.To(((SolidColorBrush)Tokens.Brush(to)).Color, Motion.Or0(Motion.Hover)));
    }

    /// The pair of a property: the key quiet in its column, the value beside it. The words of a value
    /// take the line height of the key, so both stand on one base line.
    public static FrameworkElement Property(string key, UIElement value)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(KeyColumn + KeyGap) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(Line(key, "QuietText"));
        value.SetValue(TextBlock.LineHeightProperty, Tokens.Get<double>("TextSmall") * LineFactor);
        value.SetValue(TextBlock.LineStackingStrategyProperty, LineStackingStrategy.BlockLineHeight);
        Grid.SetColumn(value, 1);
        grid.Children.Add(value);
        return grid;
    }

    /// The deck of a card or a release: its icon in its colour and its name; a click opens it.
    public static FrameworkElement Deck(Aiko.Core.Office.OfficeDeck? deck, string name, Action? open)
    {
        var icon = OfficeLook.DeckIcon(deck, GlyphSize.Small);
        icon.Width = icon.Height = 14;
        var words = Line(name, "Muted");
        // In the middle of the first line of the name, on a whole pixel.
        icon.Margin = new Thickness(0, Math.Round((words.LineHeight - icon.Height) / 2), 6, 0);
        words.TextWrapping = TextWrapping.Wrap;
        icon.VerticalAlignment = VerticalAlignment.Top;
        // A dock and not a stack: in a narrow panel the name wraps under itself instead of being cut.
        DockPanel.SetDock(icon, Dock.Left);
        var row = new DockPanel { LastChildFill = true, Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, Children = { icon, words } };
        if (open is not null)
        {
            row.Cursor = Cursors.Hand;
            row.ToolTip = Aiko.Core.Strings.OfficeChipDeckTip;
            var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush("Muted")).Color);
            words.Foreground = ink;
            Widgets.FadeOnHover(row, ink, "Muted", "Ink");
            row.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                open();
            };
        }

        return row;
    }

    /// The head of a section: its name quiet, then its count, 8 apart: «Чек-лист 0 из 4». The count goes
    /// under a name that leaves it no room; a longer name is cut.
    public static WrapPanel Head(string name, string count)
    {
        var words = Line(name, "QuietText");
        words.TextWrapping = TextWrapping.NoWrap;
        words.TextTrimming = TextTrimming.CharacterEllipsis;
        words.Margin = new Thickness(0, 0, 8, 0);
        return new WrapPanel { Children = { words, Line(count, "QuietText") } };
    }

    /// A ticked line: «[ ]» quiet or «[x]» positive in the column of signs, the words beside it.
    /// A line under the mouse is ink, the others take their tone.
    /// remove: the cross that shows on the right under the mouse and takes the line out (D-480).
    /// under: a quiet line under the words, «теперь: …» of a ticked criterion (D-553).
    /// linked: the words with their links in place of the plain text (Linked).
    public static FrameworkElement Ticked(bool done, string text, string tone, Action? click, Action? remove = null, string? removeTip = null, string? under = null, TextBlock? linked = null)
    {
        var sign = SignMark.Create(done ? StateSign.Done : StateSign.Open);
        sign.VerticalAlignment = VerticalAlignment.Top;
        sign.LineHeight = Tokens.Get<double>("TextSmall") * LineFactor;
        sign.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        var words = linked ?? Line(text, tone);
        words.Margin = new Thickness(SignGap, 0, 0, 0);
        if (under is not null)
        {
            words.Inlines.Add(new LineBreak());
            words.Inlines.Add(new Run(under) { Foreground = Tokens.Brush("QuietText") });
        }

        var row = new DockPanel { LastChildFill = true, Background = Brushes.Transparent };
        DockPanel.SetDock(sign, Dock.Left);
        row.Children.Add(sign);

        // The cross has its own place at the end of the line, kept while it is hidden: the words
        // wrap before it and do not move when it shows.
        if (remove is not null)
        {
            var cross = RemoveCross(row, remove, removeTip);
            DockPanel.SetDock(cross, Dock.Right);
            row.Children.Add(cross);
        }

        row.Children.Add(words);
        if (click is not null)
        {
            row.Cursor = Cursors.Hand;
            if (tone != "Ink")
            {
                var ink = new SolidColorBrush(((SolidColorBrush)Tokens.Brush(tone)).Color);
                words.Foreground = ink;
                Widgets.FadeOnHover(row, ink, tone, "Ink");
            }

            row.MouseLeftButtonUp += (_, e) =>
            {
                if (e.OriginalSource is DependencyObject source && FindButton(source) is not null)
                {
                    return;
                }

                e.Handled = true;
                click();
            };
        }

        return row;
    }

    private static Button? FindButton(DependencyObject? element)
    {
        while (element is not null and not Button)
        {
            element = VisualTreeHelper.GetParent(element) ?? LogicalTreeHelper.GetParent(element);
        }

        return element as Button;
    }

    /// The bar over a checklist or the criteria: one division per line in the colour of the deck,
    /// a ticked one bright and an open one at the first step (D-551). lit: how many of the ticked
    /// ones are lit yet, for the moment of done.
    public static IReadOnlyList<FlatDivision> Divisions(IEnumerable<bool> ticks, Brush deck, int lit = int.MaxValue)
    {
        var shown = 0;
        return [.. ticks.Select(done => new FlatDivision(deck, done && shown++ < lit ? StepBars.Levels - 1 : 0))];
    }

    /// The cross of a line, shown under the mouse: the square of a row
    /// action, taken out of the height of the line, so the line stays as high as its text.
    private static Button RemoveCross(FrameworkElement row, Action remove, string? tip)
    {
        var cross = Widgets.IconAction("cross", tip, remove, ActionSize.Row, "Destructive", "QuietText");
        cross.Opacity = 0;
        cross.VerticalAlignment = VerticalAlignment.Top;
        cross.Margin = new Thickness(SignGap, -2, 0, -2);
        row.MouseEnter += (_, _) => Widgets.Fade(cross, on: true);
        row.MouseLeave += (_, _) => Widgets.Fade(cross, on: false);
        return cross;
    }

    private static void Clickable(TextBlock text, string tone, Action click)
    {
        text.Cursor = Cursors.Hand;
        text.Background = Brushes.Transparent;
        Widgets.FadeOnHover(text, tone, "Ink");
        text.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            click();
        };
    }
}
