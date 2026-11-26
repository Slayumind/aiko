using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The parts of a document window of the Office, shared by the card and the release: a field
/// that looks like the text around it, a chip of a property with its list, a ticked line and the
/// field of a new line (D-479, D-480, D-493).
static class OfficeFields
{
    /// A text field without a frame that looks like the text around it.
    public static TextBox Bare(string size, string tone, FontWeight weight) => new()
    {
        FontFamily = Tokens.Mono,
        FontSize = Tokens.Get<double>(size),
        FontWeight = weight,
        Foreground = Tokens.Brush(tone),
        CaretBrush = Tokens.Brush("Ink"),
        Background = Brushes.Transparent,
        BorderThickness = new Thickness(0),
        Padding = new Thickness(0),
        TextWrapping = TextWrapping.Wrap,
        FocusVisualStyle = null,

        // The text of a TextBox starts 2 inside it, for the caret: this puts the text on the edge
        // of the column, as the labels and lines around it.
        Margin = new Thickness(-2, 0, -2, 0),
    };

    /// A field with quiet words in it while it is empty.
    public static FrameworkElement Placeholder(TextBox field, string words)
    {
        var hint = new TextBlock
        {
            Text = words,
            FontFamily = Tokens.Mono,
            FontSize = field.FontSize,
            Foreground = Tokens.Brush("QuietText"),
            IsHitTestVisible = false,
            Margin = new Thickness(field.Margin.Left + 2, 0, 0, 0),
        };
        void Show() => hint.Visibility = field.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        field.TextChanged += (_, _) => Show();
        Show();
        var grid = new Grid();
        grid.Children.Add(field);
        grid.Children.Add(hint);
        return grid;
    }

    /// A chip of a property: its name in quiet words and its value. A click opens its list under
    /// the chip; opened gets the list, so the window can close it on the next change. A chip
    /// without choices only shows its value.
    public static Grid Chip(string key, string value, bool quiet, string? icon, Func<FrameworkElement, UIElement[]>? choices, Action<Popup>? opened = null)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal };
        content.Children.Add(Mono(key, "QuietText"));
        if (icon is not null)
        {
            var glyph = Glyph.Draw(icon, GlyphSize.Small, "Ink");
            glyph.Margin = new Thickness(6, 0, 0, 0);
            content.Children.Add(glyph);
        }

        var words = Mono(value, quiet ? "QuietText" : "Ink");
        words.Margin = new Thickness(icon is null ? 6 : 4, 0, 0, 0);
        content.Children.Add(words);

        var chip = new Grid { Margin = new Thickness(0, 0, 8, 8) };
        chip.Children.Add(OfficeLook.Chip(content));
        if (choices is null)
        {
            return chip;
        }

        Clickable(chip, () =>
        {
            var list = OfficeParts.ChoiceList(chip, choices(chip));
            PopupZoom.Fit(list);
            opened?.Invoke(list);
            list.IsOpen = true;
        });
        return chip;
    }

    /// A chip that goes somewhere on a click, as the deck of a release opens its deck. It lights
    /// under the mouse as a chip with a list does.
    public static Grid LinkChip(string key, string value, string tip, Action open)
    {
        var chip = Chip(key, value, quiet: false, null, null);
        chip.ToolTip = tip;
        Clickable(chip, open);
        return chip;
    }

    private static void Clickable(Grid chip, Action click)
    {
        var hover = new PixelBorder { Background = Tokens.Brush("HoverLayer"), Opacity = 0, IsHitTestVisible = false };
        chip.Cursor = Cursors.Hand;
        chip.Children.Add(hover);
        chip.MouseEnter += (_, _) => Fade(hover, on: true);
        chip.MouseLeave += (_, _) => Fade(hover, on: false);
        chip.MouseLeftButtonUp += (_, _) => click();
    }

    /// "[x] text" in Positive or "[ ] text" in QuietText (D-493). A click on the line ticks it;
    /// the cross on the right, shown under the mouse, takes it out (D-480).
    public static FrameworkElement TickRow(bool done, string text, Action tick, Action remove, string removeTip)
    {
        var mark = Text(done ? "[x] " : "[ ] ", "TextBody", done ? "Positive" : "QuietText", FontWeights.Normal);
        mark.VerticalAlignment = VerticalAlignment.Top;
        var words = Text(text, "TextBody", done ? "Muted" : "Ink", FontWeights.Normal);
        words.TextWrapping = TextWrapping.Wrap;
        words.VerticalAlignment = VerticalAlignment.Top;

        // The square of a row action, taken out of the height of the line: the line stays as high
        // as its text.
        var cross = IconAction("cross", removeTip, remove, ActionSize.Row, "Destructive", "QuietText");
        cross.Opacity = 0;
        cross.VerticalAlignment = VerticalAlignment.Top;
        cross.Margin = new Thickness(0, -4, 0, -4);

        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(cross, Dock.Right);
        line.Children.Add(cross);
        DockPanel.SetDock(mark, Dock.Left);
        line.Children.Add(mark);
        line.Children.Add(words);

        var row = Outdented(line, 1);
        row.Cursor = Cursors.Hand;
        LightOnHover(row);
        row.MouseEnter += (_, _) => Fade(cross, on: true);
        row.MouseLeave += (_, _) => Fade(cross, on: false);
        row.MouseLeftButtonUp += (_, _) =>
        {
            if (!cross.IsMouseOver)
            {
                tick();
            }
        };
        return row;
    }

    /// The field of a new line at the end of a ticked list: "[ ]" and the words. Enter adds the
    /// line and empties the field; Esc empties it.
    public static FrameworkElement NewTickRow(TextBox field, string hint, Action<string> add)
    {
        field.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter && field.Text.Trim().Length > 0)
            {
                e.Handled = true;
                var text = field.Text;
                field.Text = "";
                add(text);
            }
            else if (e.Key == Key.Escape && field.Text.Length > 0)
            {
                e.Handled = true;
                field.Text = "";
            }
        };

        var mark = Text("[ ] ", "TextBody", "QuietText", FontWeights.Normal);
        mark.VerticalAlignment = VerticalAlignment.Top;
        var line = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(mark, Dock.Left);
        line.Children.Add(mark);
        line.Children.Add(Placeholder(field, hint));

        // In a slot of its own: the page sets the gap above it, the row keeps its outdent.
        return new Border { Child = Outdented(line, 1) };
    }

    /// How far the ground of a row of a document reaches past the column on each side.
    public const double Outdent = 6;

    /// A row of a document whose text stands on the edge of the column, as its section label does,
    /// while its lit ground reaches Outdent past the edge on both sides.
    public static Border Outdented(UIElement child, double step) => new()
    {
        Child = child,
        Padding = new Thickness(Outdent, step, Outdent, step),
        Margin = new Thickness(-Outdent, 0, -Outdent, 0),
    };

    /// The question before something goes for good, in the look of the archive's question: a panel
    /// over the page without a dark layer, the buttons in words (D-485). A click beside the panel
    /// goes nowhere: the question waits for its answer or Esc. The layer is the page's own, and
    /// the page empties it to close the question. It stands QuestionTop from the top of the main
    /// window, or QuestionTopDocument in a document window, which is shorter.
    public static void Ask(Grid layer, string title, string body, string yes, Action answered, Action cancel, bool document = true)
    {
        var words = Text(body, "TextBody", "Muted", FontWeights.Normal);
        words.TextWrapping = TextWrapping.Wrap;
        words.Margin = new Thickness(0, 10, 0, 0);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        buttons.Children.Add(Flat(Strings.Cancel, cancel, ghost: false));
        var confirm = Flat(yes, answered, ghost: false, danger: true);
        confirm.Margin = new Thickness(8, 0, 0, 0);
        buttons.Children.Add(confirm);

        var content = new StackPanel();
        content.Children.Add(Text(title, "TextBody", "Ink", FontWeights.Medium));
        content.Children.Add(words);
        content.Children.Add(buttons);

        var panel = new FloatingPanel
        {
            Width = 420,
            Padding = new Thickness(20, 18, 20, 16),
            Margin = new Thickness(0, Tokens.Get<double>(document ? "QuestionTopDocument" : "QuestionTop"), 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Child = content,
        };
        layer.Children.Clear();
        layer.Background = Brushes.Transparent;
        layer.Children.Add(panel);
        layer.Visibility = Visibility.Visible;
        Motion.PopIn(panel, above: false);
        buttons.Children[0].Focus();
    }

    /// A field of one line that saves on Enter and when it loses the keyboard, and goes back to the
    /// saved text on Esc. An empty text is not saved.
    public static void SaveOnLeave(TextBox field, Func<string> saved, Action<string> save)
    {
        field.AcceptsReturn = false;
        void Save()
        {
            var text = field.Text.Trim();
            if (text.Length == 0)
            {
                field.Text = saved();
            }
            else if (text != saved())
            {
                save(text);
            }
        }

        field.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                Save();
                Keyboard.ClearFocus();
            }
            else if (e.Key == Key.Escape && field.Text != saved())
            {
                e.Handled = true;
                field.Text = saved();
            }
        };
        field.LostKeyboardFocus += (_, _) => Save();
    }
}
