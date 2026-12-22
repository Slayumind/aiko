using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using Aiko.Checks;

namespace Aiko.App.Tests;

/// A yes or no is one control everywhere: «[x] name» or «[ ] name», a whole row that hears the click
/// (Keyline, «Choice and hover»).
public sealed class TickLookTests
{
    [Fact]
    public void The_sign_stands_before_the_name_and_shows_only_when_it_is_on() => Window.Run(() =>
    {
        var tick = Made();
        Assert.Equal("[ ]", Sign(tick));

        tick.IsChecked = true;
        Window.Laid(tick);
        Assert.Equal("[x]", Sign(tick));
    });

    [Fact]
    public void The_whole_row_hears_the_click() => Window.Run(() =>
    {
        var tick = Made();
        var row = Window.Laid(new Border { Width = 400, Child = tick });

        // The far end of the row, where no letter stands, and the line that says what it does.
        foreach (var at in new[] { new Point(row.ActualWidth - 2, 4), new Point(row.ActualWidth - 2, row.ActualHeight - 2), new Point(12, 4) })
        {
            Assert.NotNull(VisualTreeHelper.HitTest(tick, at));
        }
    });

    [Fact]
    public void The_keyboard_reaches_it_and_its_focus_has_a_look() => Window.Run(() =>
    {
        var tick = Made();
        Window.Laid(new AdornerDecorator { Child = tick });

        Assert.True(tick.Focusable && tick.IsTabStop);
        Assert.Same(Application.Current.Resources[SystemParameters.FocusVisualStyleKey], tick.FocusVisualStyle);
        Assert.True(PointerDoor.Focus(tick));
        ((IToggleProvider)new CheckBoxAutomationPeer(tick)).Toggle();
        Assert.True(tick.IsChecked);
    });

    [Fact]
    public void A_screen_reader_hears_the_name_the_state_and_what_it_does() => Window.Run(() =>
    {
        var tick = Made();
        var heard = new CheckBoxAutomationPeer(tick);
        Assert.Equal("Garden", heard.GetName());
        Assert.Equal(AutomationControlType.CheckBox, heard.GetAutomationControlType());
        Assert.Equal(System.Windows.Automation.ToggleState.Off, ((IToggleProvider)heard).ToggleState);
        Assert.Equal("What it does", heard.GetHelpText());

        // A line that changes while the page is open is heard as it is now.
        var line = new TextBlock { Text = "Before" };
        Ticks.SetWhat(tick, line);
        line.Text = "After";
        Assert.Equal("After", heard.GetHelpText());
    });

    [Fact]
    public void The_name_is_one_step_brighter_under_the_mouse_and_what_it_does_stays_quieter() => Window.Run(() =>
    {
        var tick = Made();
        Window.Laid(tick);
        Assert.Equal(Tokens.Colour("MutedColor"), Tone(tick, "Garden"));

        PointerDoor.Enter(tick);
        PointerDoor.Pump(Motion.Hover.TimeSpan + TimeSpan.FromMilliseconds(100));

        Assert.Equal(Tokens.Colour("InkColor"), Tone(tick, "Garden"));
        Assert.Equal(Tokens.Colour("QuietTextColor"), Tone(tick, "What it does"));
    });

    [Fact]
    public void Every_style_of_a_button_draws_the_focus_of_Keyline() => Window.Run(() =>
    {
        var ring = Application.Current.Resources[SystemParameters.FocusVisualStyleKey];
        var styles = OfficeParts.Controls.Keys.OfType<string>()
            .Select(key => (key, style: OfficeParts.Controls[key] as Style))
            .Where(pair => pair.style is not null && typeof(ButtonBase).IsAssignableFrom(pair.style.TargetType))
            .ToList();
        Assert.NotEmpty(styles);

        Assert.All(styles, pair =>
        {
            var button = (ButtonBase)Activator.CreateInstance(pair.style!.TargetType)!;
            button.Style = pair.style;
            Window.Laid(button);
            Assert.True(ReferenceEquals(ring, button.FocusVisualStyle) || ReferenceEquals(Widgets.FocusInside, button.FocusVisualStyle),
                $"{pair.key} draws the focus of Windows");
        });
    });

    private static CheckBox Made()
    {
        var tick = new CheckBox { Style = (Style)OfficeParts.Controls["Tick"], Content = "Garden" };
        Ticks.SetWhat(tick, "What it does");
        return Window.Laid(tick);
    }

    private static string Sign(CheckBox tick) =>
        string.Concat(Window.All<TextBlock>(tick).First(text => text.Inlines.Count == 3).Inlines.OfType<Run>().Select(run => run.Text));

    private static Color Tone(CheckBox tick, string words) =>
        ((SolidColorBrush)Window.All<TextBlock>(tick).First(text => text.Text == words).Foreground).Color;
}
