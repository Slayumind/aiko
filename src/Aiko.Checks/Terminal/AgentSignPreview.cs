using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.App;

namespace Aiko.Checks;

/// For the owner's choice only: the window as it would look with the sign of an agent in place of
/// its name, in the row of a session and in the choice at the plus. Variant 1 is the filled sign of
/// the icon set, variant 2 the outlined sign of the Cyberlution mockup. The product keeps the word
/// until the choice is made; this walks a drawn panel and swaps the words for signs.
static class AgentSignPreview
{
    private const double Side = 15;

    // The outlined signs of the mockup (docs/artifact/cyberlution/icons.js), on a 24 grid.
    private const string ClaudeOutline = "M12 8L12 0.5M14.83 9.17L17.3 6.7M16 12L23.5 12M14.83 14.83L17.3 17.3M12 16L12 23.5M9.17 14.83L6.7 17.3M8 12L0.5 12M9.17 9.17L6.7 6.7";
    private const string CodexOutline = "M17.5 2.47L23 12L17.5 21.53L6.5 21.53L1 12L6.5 2.47ZM7.5 8.5L11 12L7.5 15.5M13 15.5H17";

    public static void Apply(FrameworkElement panel, int variant)
    {
        panel.Measure(new Size(panel.Width, panel.Height));
        panel.Arrange(new Rect(0, 0, panel.Width, panel.Height));
        panel.UpdateLayout();
        foreach (var text in Tree.Walk(panel).OfType<TextBlock>().ToList())
        {
            var agent = text.Text is "Codex" or "Claude" ? text.Text
                : text.Text.StartsWith("Codex · ", StringComparison.Ordinal) ? "Codex"
                : null;
            if (agent is null)
            {
                continue;
            }

            var sign = Sign(agent, variant, text.Foreground);
            if (ButtonOf(text) is { } button)
            {
                sign.Margin = new Thickness(3, 0, 3, 0);
                button.Content = sign;
                continue;
            }

            if (Parent(text) is DockPanel line)
            {
                var rest = text.Text.Length > agent.Length ? text.Text[(agent.Length + 3)..] : "";
                var aside = new StackPanel { Orientation = Orientation.Horizontal, Margin = text.Margin, VerticalAlignment = VerticalAlignment.Center };
                if (rest.Length > 0)
                {
                    aside.Children.Add(new TextBlock { Text = rest, FontFamily = text.FontFamily, FontSize = text.FontSize, Foreground = text.Foreground, VerticalAlignment = VerticalAlignment.Center });
                    sign.Margin = new Thickness(6, 0, 0, 0);
                }

                aside.Children.Add(sign);
                DockPanel.SetDock(aside, DockPanel.GetDock(text));
                var at = line.Children.IndexOf(text);
                line.Children.RemoveAt(at);
                line.Children.Insert(at, aside);
            }
        }

        panel.UpdateLayout();
    }

    private static FrameworkElement Sign(string agent, int variant, Brush brush)
    {
        if (variant == 1)
        {
            var mark = Glyph.Draw(agent == "Codex" ? "agent-codex" : "agent-claude", GlyphSize.List, brush);
            mark.VerticalAlignment = VerticalAlignment.Center;
            return mark;
        }

        return new Path
        {
            Data = Geometry.Parse(agent == "Codex" ? CodexOutline : ClaudeOutline),
            Stroke = brush,
            StrokeThickness = 1,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            Stretch = Stretch.Uniform,
            Width = Side,
            Height = Side,
            VerticalAlignment = VerticalAlignment.Center,
        };
    }

    /// The button a word of the plus stands in, a few levels up; null for a word of a row.
    private static Button? ButtonOf(DependencyObject text)
    {
        var at = Parent(text);
        for (var step = 0; step < 4 && at is not null and not DockPanel; step++, at = Parent(at))
        {
            if (at is Button button)
            {
                return button;
            }
        }

        return null;
    }

    private static DependencyObject? Parent(DependencyObject child) =>
        LogicalTreeHelper.GetParent(child) ?? VisualTreeHelper.GetParent(child);
}
