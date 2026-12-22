using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Aiko.Checks;

namespace Aiko.App.Tests;

/// A field with a frame: its line grows one step brighter under the mouse and is Ink while the keyboard
/// is in it (Keyline, «Forms»), so the two never look alike, and the blue line of the Windows template never shows, under the mouse or with the keyboard.
public sealed class FieldLookTests
{
    [Fact]
    public void The_line_of_a_field_is_a_step_brighter_under_the_mouse_and_ink_with_the_keyboard() => Window.Run(() =>
    {
        var field = new TextBox { Text = "Garden" };
        Widgets.Field(field);
        Window.Laid(new AdornerDecorator { Child = field });

        Assert.Equal(Tokens.Colour("HairlineColor"), Line(field));
        PointerDoor.Enter(field);
        PointerDoor.Pump(Motion.Hover.TimeSpan + TimeSpan.FromMilliseconds(100));
        Assert.Equal(Tokens.Colour("MutedColor"), Line(field));
        Assert.True(PointerDoor.Focus(field));
        Assert.Equal(Tokens.Colour("InkColor"), Line(field));
    });

    [Fact]
    public void The_room_inside_a_field_is_its_padding_once() => Window.Run(() =>
    {
        var field = new TextBox { Text = "Garden" };
        Widgets.Field(field);
        Window.Laid(field);
        var high = field.ActualHeight;

        field.Padding = new Thickness(0);
        Window.Laid(field);

        Assert.Equal(12, high - field.ActualHeight, 1);
    });

    private static Color Line(TextBox field) =>
        ((SolidColorBrush)Window.All<Border>(field).First(border => border.BorderThickness.Left > 0).BorderBrush).Color;
}
