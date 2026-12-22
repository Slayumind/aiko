using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Aiko.Core;

namespace Aiko.App;

/// How Aiko moves, in one place (DESIGN.md, «Язык движения», D-161).
///
/// Everything here runs only in answer to the mouse, the keyboard or new data. Nothing loops, and
/// an animation that has finished leaves no timer behind. Motion is off when Windows is asked to
/// show fewer animations, and for --snapshot, which would otherwise catch a window half faded in.
static class Motion
{
    // Three times, and no other (D-609): a press, a change of the screen, a hover. The numbers are
    // tokens (D-618).

    /// A small press-in on anything clickable.
    public static readonly Duration Press = new(TimeSpan.FromMilliseconds(Tokens.Get<double>("MotionPress")));

    /// A change of the screen, of a scale and of the layout: a page or a view that takes the place
    /// of another, a panel or a list that opens, rows that make room, a menu that comes up, one
    /// division after another in a moment of done.
    public static readonly Duration Screen = new(TimeSpan.FromMilliseconds(Tokens.Get<double>("MotionScreen")));

    /// The one hover (D-540) and the choice of a row: words and icons grow brighter over this time,
    /// and so does the colour of a limit.
    public static readonly Duration Hover = new(TimeSpan.FromMilliseconds(Tokens.Get<double>("MotionHover")));

    // Waits and rhythms, not motions.

    /// A card that opens when the mouse rests on something waits as long as a tip, so it does not
    /// jump out while the mouse only passes by (D-541).
    public static readonly TimeSpan TipDelay = TimeSpan.FromMilliseconds(800);

    /// The beat of the dots while a terminal starts, and the delay from one dot to the next.
    public static readonly Duration LoaderBeat = new(TimeSpan.FromMilliseconds(1200));
    public static readonly TimeSpan LoaderDot = TimeSpan.FromMilliseconds(200);

    /// One frame of a hold that fills (D-589), about 60 a second.
    public static readonly TimeSpan HoldFrame = TimeSpan.FromMilliseconds(16);

    /// What the island waits for after its own motion ends before it reads the mouse again.
    public static readonly TimeSpan IslandSettle = TimeSpan.FromMilliseconds(60);

    /// The tilt of a dragged copy, the distance that starts a drag and the pale place it left: the
    /// same for the rows of sessions and the cards of the Office.
    public const double DragStart = 6;
    public const double DragTilt = -2;
    public const double DragPale = 0.3;

    public const double PressedScale = 0.97;
    public const double AppearShift = 4;

    private static bool TurnedOff;

    public static bool IsOn => !TurnedOff && SystemParameters.ClientAreaAnimation;

    /// For snapshots: they draw a window at once and read the pixels.
    public static void TurnOff() => TurnedOff = true;

    public static IEasingFunction Standard { get; } = Freeze(new BezierEase(CubicBezier.Standard));

    public static IEasingFunction Spring { get; } = Freeze(new BezierEase(CubicBezier.Spring));

    /// For what goes away: slow at the start and fast at the end. With Standard a fade loses most of
    /// its colour in the first third and reads as a jump.
    public static IEasingFunction Exit { get; } = Freeze(new BezierEase(new CubicBezier(0.4, 0, 1, 1)));

    /// A dragged copy that lands in its place: fast at the start, soft at the end.
    public static IEasingFunction Glide { get; } = Freeze(new QuadraticEase { EasingMode = EasingMode.EaseOut });

    public static Duration Or0(Duration duration) => IsOn ? duration : new Duration(TimeSpan.Zero);

    public static DoubleAnimation To(double value, Duration duration, IEasingFunction easing) =>
        new(value, Or0(duration)) { EasingFunction = easing };

    public static ColorAnimation To(Color value, Duration duration) =>
        new(value, Or0(duration)) { EasingFunction = Standard };

    // ---- Motion.Press: a small press-in on anything clickable ----

    public static readonly DependencyProperty PressProperty = DependencyProperty.RegisterAttached(
        "Press", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnPressChanged));

    public static bool GetPress(DependencyObject element) => (bool)element.GetValue(PressProperty);

    public static void SetPress(DependencyObject element, bool value) => element.SetValue(PressProperty, value);

    private static void OnPressChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not UIElement element || e.NewValue is not true)
        {
            return;
        }

        var scale = new ScaleTransform(1, 1);
        element.RenderTransformOrigin = new Point(0.5, 0.5);
        element.RenderTransform = scale;

        // Pressed at once; the pointer leaving undoes the look and coming back restores it, as long
        // as the button is still held (react-aria usePress).
        element.PreviewMouseLeftButtonDown += (_, _) => ScaleTo(scale, PressedScale, Press, Standard);
        element.PreviewMouseLeftButtonUp += (_, _) => ScaleTo(scale, 1, Screen, Standard);
        element.MouseLeave += (_, _) => ScaleTo(scale, 1, Screen, Standard);
        element.MouseEnter += (_, e) =>
        {
            if (e.LeftButton == System.Windows.Input.MouseButtonState.Pressed && element.IsMouseCaptureWithin)
            {
                ScaleTo(scale, PressedScale, Press, Standard);
            }
        };
    }

    private static void ScaleTo(ScaleTransform scale, double value, Duration duration, IEasingFunction easing)
    {
        var animation = To(value, duration, easing);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    // ---- Motion.Appear: fades in and rises a few pixels when it becomes visible ----

    public static readonly DependencyProperty AppearProperty = DependencyProperty.RegisterAttached(
        "Appear", typeof(bool), typeof(Motion), new PropertyMetadata(false, OnAppearChanged));

    public static bool GetAppear(DependencyObject element) => (bool)element.GetValue(AppearProperty);

    public static void SetAppear(DependencyObject element, bool value) => element.SetValue(AppearProperty, value);

    private static void OnAppearChanged(DependencyObject target, DependencyPropertyChangedEventArgs e)
    {
        if (target is not FrameworkElement element || e.NewValue is not true)
        {
            return;
        }

        element.IsVisibleChanged += (_, change) =>
        {
            if (change.NewValue is true)
            {
                Appear(element);
            }
        };
    }

    public static void Appear(UIElement element)
    {
        if (!IsOn)
        {
            element.Opacity = 1;
            return;
        }

        var shift = element.RenderTransform as TranslateTransform ?? new TranslateTransform();
        element.RenderTransform = shift;

        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Screen) { EasingFunction = Standard });
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(AppearShift, 0, Screen) { EasingFunction = Standard });
    }

    // ---- Motion.PopIn: how every menu and list comes up (D-342) ----

    /// A list or menu comes up from its anchor over Screen, from 0.95 of its size and 8 px away from
    /// the anchor, fading in (shadcn, Radix; research of 2026-10-26). The element's own render
    /// transform is replaced.
    public const double PopScale = 0.95;
    public const double PopShift = 8;

    /// above: the element stands above its anchor, so it grows from its bottom edge and rises.
    /// Opens a popup with what it shows already at the start of PopIn. Opened first, the window of
    /// the popup could draw one frame of the finished picture, and the motion then jumped back to
    /// nothing: a blink that came only sometimes.
    public static void OpenPopup(System.Windows.Controls.Primitives.Popup popup, FrameworkElement shown, bool above)
    {
        PopIn(shown, above);
        popup.IsOpen = true;
    }

    /// For what hangs on its anchor, as the list of a field: it has nowhere to come from, so it only
    /// fades in.
    public static void FadeIn(UIElement element) =>
        element.BeginAnimation(UIElement.OpacityProperty, IsOn ? new DoubleAnimation(0, 1, Screen) { EasingFunction = Standard } : null);

    public static void PopIn(FrameworkElement element, bool above)
    {
        element.RenderTransformOrigin = new Point(0.5, above ? 1 : 0);
        if (!IsOn)
        {
            element.RenderTransform = Transform.Identity;
            element.Opacity = 1;
            return;
        }

        var scale = new ScaleTransform(PopScale, PopScale);
        var shift = new TranslateTransform(0, above ? PopShift : -PopShift);
        element.RenderTransform = new TransformGroup { Children = { scale, shift } };

        var grow = new DoubleAnimation(PopScale, 1, Screen) { EasingFunction = Standard };
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
        shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, Screen) { EasingFunction = Standard });
        element.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Screen) { EasingFunction = Standard });
    }

    private static T Freeze<T>(T freezable)
        where T : Freezable
    {
        freezable.Freeze();
        return freezable;
    }
}

/// A WPF easing that follows a CSS cubic-bezier curve.
sealed class BezierEase : EasingFunctionBase
{
    private readonly CubicBezier _curve;

    public BezierEase(CubicBezier curve)
    {
        _curve = curve;
        EasingMode = EasingMode.EaseIn;
    }

    // EaseIn hands the time straight through, so the curve itself is the whole shape.
    protected override double EaseInCore(double normalizedTime) => _curve.Ease(normalizedTime);

    protected override Freezable CreateInstanceCore() => new BezierEase(_curve);
}
