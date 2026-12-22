using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Aiko.App;

/// The one hover of the window (D-540): under the mouse the texts, icons and lines of an element
/// grow one step brighter, quiet to muted and muted to ink, over Motion.Hover. Nothing lays a
/// ground under them: a ground means "chosen". Colours of states and decks keep their own, and a
/// button inside keeps its own hover.
internal static class Hover
{
    /// How lit an element is, from 0 to 1. Its opacity is the level: the fade of every hover
    /// animates it, and what Brighten bound follows. It is never drawn.
    internal static FrameworkElement Light() => new Border { Opacity = 0, IsHitTestVisible = false };

    /// Lights the element under the mouse: its texts, icons and lines fade one step brighter.
    /// Returns the light, so a row that stays lit for another reason can light it too.
    internal static FrameworkElement On(FrameworkElement target)
    {
        var light = Light();
        Brighten(target, light);
        target.MouseEnter += (_, _) => Fade(light, on: true);
        target.MouseLeave += (_, _) => Fade(light, on: false);
        WhenBornUnderMouse(target, () =>
        {
            light.BeginAnimation(UIElement.OpacityProperty, null);
            light.Opacity = 1;
        });
        return light;
    }

    /// An element drawn anew right under the mouse starts lit, without a fade: a redraw must not
    /// blink the row the person points at. WPF raises no MouseEnter for it until the mouse moves.
    internal static void WhenBornUnderMouse(UIElement target, Action lit)
    {
        if (target is not FrameworkElement element)
        {
            return;
        }

        element.Loaded += (_, _) =>
        {
            if (element.ActualWidth <= 0 || !element.IsVisible)
            {
                return;
            }

            var at = System.Windows.Input.Mouse.GetPosition(element);
            if (at.X >= 0 && at.Y >= 0 && at.X < element.ActualWidth && at.Y < element.ActualHeight)
            {
                lit();
            }
        };
    }

    /// The fade of every hover: the light goes on or off over Motion.Hover.
    internal static void Fade(UIElement light, bool on) =>
        light.BeginAnimation(UIElement.OpacityProperty, Motion.To(on ? 1 : 0, Motion.Or0(Motion.Hover), Motion.Standard));

    /// Binds the neutral colours under scope to the light. Call it once the content is in place,
    /// and with the content of a button, not the button: a button inside scope is skipped.
    internal static void Brighten(DependencyObject scope, UIElement light)
    {
        switch (scope)
        {
            // A button has its own hover; the one of the row would take its icon away from it.
            case ButtonBase:
                return;
            case TextBlock text:
                Bind(text, TextBlock.ForegroundProperty, light);
                foreach (var inline in text.Inlines)
                {
                    if (inline is Run run)
                    {
                        Bind(run, TextElement.ForegroundProperty, light);
                    }
                }

                break;
            case GlyphMark glyph:
                Bind(glyph, GlyphMark.BrushProperty, light);
                break;
            case PixelMark mark:
                Bind(mark, PixelMark.StrokeProperty, light);
                break;
            case Shape shape:
                Bind(shape, Shape.StrokeProperty, light);
                Bind(shape, Shape.FillProperty, light);
                break;
            case Border border:
                Bind(border, Border.BorderBrushProperty, light);
                break;
        }

        foreach (var child in LogicalTreeHelper.GetChildren(scope))
        {
            if (child is DependencyObject element)
            {
                Brighten(element, light);
            }
        }
    }

    /// One step brighter: the quiet text becomes muted, muted becomes ink, a hairline becomes
    /// muted, and the colours of a limit near its end climb the same way (D-537, D-613). Every other
    /// colour is a state, a deck or already the brightest, and stays.
    internal static Color? Step(Color colour) =>
        Is(colour, "QuietTextColor") ? Tokens.Colour("MutedColor")
        : Is(colour, "MutedColor") ? Tokens.Colour("InkColor")
        : Is(colour, "HairlineColor") ? Tokens.Colour("MutedColor")
        : Is(colour, "LimitNearMutedColor") ? Tokens.Colour("LimitNearColor")
        : Is(colour, "LimitCloseMutedColor") ? Tokens.Colour("CautionColor")
        : Is(colour, "LimitEndMutedColor") ? Tokens.Colour("DestructiveColor")
        : null;

    /// The same colour as the token, by its four bytes. A colour that came out of an animation
    /// keeps the fractions of scRGB, and == told it apart from its token: the name of a tab that
    /// faded to Muted did not light up under the mouse.
    private static bool Is(Color colour, string token)
    {
        var other = Tokens.Colour(token);
        return colour.A == other.A && colour.R == other.R && colour.G == other.G && colour.B == other.B;
    }

    // ---- Hover.Template: the same hover for a control drawn by a XAML template ----

    /// Set on a style: the part named Content takes the control's foreground one step brighter
    /// under the mouse, and the part named Line its border. They follow the control, so a chosen
    /// state set by a trigger still shows.
    public static readonly DependencyProperty TemplateProperty = DependencyProperty.RegisterAttached(
        "Template", typeof(bool), typeof(Hover), new PropertyMetadata(false, OnTemplateChanged));

    public static bool GetTemplate(DependencyObject element) => (bool)element.GetValue(TemplateProperty);

    public static void SetTemplate(DependencyObject element, bool value) => element.SetValue(TemplateProperty, value);

    /// The light of a control with Hover.Template, for a template that binds to its level.
    public static readonly DependencyProperty LightProperty = DependencyProperty.RegisterAttached(
        "Light", typeof(FrameworkElement), typeof(Hover));

    public static FrameworkElement? GetLight(DependencyObject element) => (FrameworkElement?)element.GetValue(LightProperty);

    public static void SetLight(DependencyObject element, FrameworkElement? value) => element.SetValue(LightProperty, value);

    /// For a template that names no part: a brush of the control and the level of its light make the
    /// colour of the part, one step brighter under the mouse. A trigger of the template still wins.
    public static IMultiValueConverter Following { get; } = new FollowBlend();

    /// The two values of a switch, Off [On] (D-438): bound to IsChecked and to the level of the light.
    public static IMultiValueConverter OffSide { get; } = new SwitchSide(on: false);

    public static IMultiValueConverter OnSide { get; } = new SwitchSide(on: true);

    /// The chosen value keeps its own colour, ink for Off and positive for On; the other is quiet
    /// and one step brighter at the level of the light.
    private sealed class SwitchSide(bool on) : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if ((values[0] is true) == on)
            {
                return Tokens.Brush(on ? "Positive" : "Ink");
            }

            var quiet = Tokens.Colour("QuietTextColor");
            var level = values[1] is double lit ? lit : 0;
            return new SolidColorBrush(Mix(quiet, Step(quiet) ?? quiet, level));
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private static void OnTemplateChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not Control control || e.NewValue is not true)
        {
            return;
        }

        var light = Light();
        control.SetValue(LightProperty, light);
        control.MouseEnter += (_, _) => Fade(light, on: true);
        control.MouseLeave += (_, _) => Fade(light, on: false);
        control.Loaded += (_, _) => Follow(control, light);
    }

    /// Binds the parts of the template once it is applied; Loaded may come again later.
    private static void Follow(Control control, FrameworkElement light)
    {
        if (control.Template?.FindName("Content", control) is FrameworkElement content
            && !BindingOperations.IsDataBound(content, TextElement.ForegroundProperty))
        {
            content.SetBinding(TextElement.ForegroundProperty, FollowingOf(control, Control.ForegroundProperty, light));
        }

        if (control.Template?.FindName("Line", control) is Border line
            && !BindingOperations.IsDataBound(line, Border.BorderBrushProperty))
        {
            line.SetBinding(Border.BorderBrushProperty, FollowingOf(control, Control.BorderBrushProperty, light));
        }
    }

    private static MultiBinding FollowingOf(Control control, DependencyProperty property, FrameworkElement light) => new()
    {
        Bindings =
        {
            new Binding(property.Name) { Source = control },
            new Binding(nameof(UIElement.Opacity)) { Source = light },
        },
        Converter = Following,
    };

    /// The control's own brush, one step brighter at the level of the light.
    private sealed class FollowBlend : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values[0] is not SolidColorBrush brush || values[1] is not double level || Step(brush.Color) is not { } bright)
            {
                return values[0];
            }

            return new SolidColorBrush(Mix(brush.Color, bright, level));
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    private static void Bind(DependencyObject element, DependencyProperty property, UIElement light)
    {
        // Only a colour set on the element itself: an inherited one belongs to its parent. The
        // brush may change, as the colour of a limit near its end does (LimitTint): the colour
        // follows it and is one step brighter at the level of the light.
        if (element.ReadLocalValue(property) is not SolidColorBrush brush || (brush.IsFrozen && Step(brush.Color) is null))
        {
            return;
        }

        var own = new SolidColorBrush(brush.Color);
        BindingOperations.SetBinding(own, SolidColorBrush.ColorProperty, new MultiBinding
        {
            Bindings =
            {
                new Binding(nameof(SolidColorBrush.Color)) { Source = brush },
                new Binding(nameof(UIElement.Opacity)) { Source = light },
            },
            Converter = new StepBlend(),
        });
        element.SetValue(property, own);
    }

    /// The colour of the brush, one step brighter at the level of the light.
    private sealed class StepBlend : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
            values[0] is Color colour && values[1] is double level
                ? Step(colour) is { } bright ? Mix(colour, bright, level) : colour
                : DependencyProperty.UnsetValue;

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }

    /// The colour between two, at a level from 0 to 1.
    private static Color Mix(Color from, Color to, double level)
    {
        level = Math.Clamp(level, 0, 1);
        byte Part(byte a, byte b) => (byte)Math.Round(a + ((b - a) * level));
        return Color.FromArgb(Part(from.A, to.A), Part(from.R, to.R), Part(from.G, to.G), Part(from.B, to.B));
    }
}
