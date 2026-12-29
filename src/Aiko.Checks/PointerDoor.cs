using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Aiko.App;

namespace Aiko.Checks;

/// The mouse and the focus of the keyboard for any picture of the checks, with no real mouse and no
/// window on the screen. AIKO_TRY_HOVER=<words> puts the pointer on the part that shows these words
/// or has them in its tip, AIKO_TRY_FOCUS=<words> draws the focus of the control around them, as the
/// keyboard would. «words#2» is the second such part. Words that are not on the picture go to the log
/// and end the run with code 1, so a picture never lies about its state.
static class PointerDoor
{
    /// Opens the doors on a surface that is laid out. The surface has a layer for adorners over it.
    public static void Open(FrameworkElement root)
    {
        if (Asked("AIKO_TRY_HOVER", root) is { } under)
        {
            Enter(under);
        }

        if (Asked("AIKO_TRY_FOCUS", root) is { } near)
        {
            Focus(near);
        }

        // The fade of a hover ends on a tick of the clock, not at once.
        Pump(Motion.Hover.TimeSpan + TimeSpan.FromMilliseconds(100));
    }

    /// True when a picture asks for the mouse or the focus: only then it needs the layer over it.
    public static bool Wanted => Words("AIKO_TRY_HOVER") is not null || Words("AIKO_TRY_FOCUS") is not null;

    /// The pointer over the part: it enters every parent from the root down, as the mouse does.
    internal static void Enter(DependencyObject part)
    {
        foreach (var element in Up(part).OfType<UIElement>().Reverse())
        {
            // The triggers of a template look at IsMouseOver, which only the real mouse sets.
            if (MouseOver is not null)
            {
                element.SetValue(MouseOver, true);
            }

            element.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, 0) { RoutedEvent = Mouse.MouseEnterEvent });
        }
    }

    /// The focus look of the control that holds the part, in the layer where WPF draws it.
    internal static bool Focus(DependencyObject part)
    {
        var control = Up(part).OfType<FrameworkElement>().FirstOrDefault(element => element.Focusable);
        if (control is null || AdornerLayer.GetAdornerLayer(control) is not { } layer)
        {
            Log.Write("AIKO_TRY_FOCUS: no control around the words takes the keyboard");
            Environment.ExitCode = 1;
            return false;
        }

        // The template of a field looks at IsKeyboardFocused, which only the real keyboard sets.
        if (Focused is not null)
        {
            control.SetValue(Focused, true);
        }

        if (control is not TextBox && control.FocusVisualStyle is { } look)
        {
            layer.Add(new Ring(control, look));
            layer.UpdateLayout();
        }

        return true;
    }

    private static readonly DependencyPropertyKey? MouseOver = KeyOf("IsMouseOverPropertyKey");

    private static readonly DependencyPropertyKey? Focused = KeyOf("IsKeyboardFocusedPropertyKey");

    private static DependencyPropertyKey? KeyOf(string name) =>
        typeof(UIElement).GetField(name, BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as DependencyPropertyKey;

    private static string? Words(string door) => Environment.GetEnvironmentVariable(door) is { Length: > 0 } words ? words : null;

    private static DependencyObject? Asked(string door, DependencyObject root)
    {
        if (Words(door) is not { } asked)
        {
            return null;
        }

        var bits = asked.Split('#');
        var which = bits.Length > 1 && int.TryParse(bits[^1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 1;
        var words = bits.Length > 1 ? string.Join('#', bits[..^1]) : asked;
        var found = Tree.Walk(root).Where(part => Says(part, words)).Skip(which - 1).FirstOrDefault();
        if (found is null)
        {
            Log.Write($"{door}: «{asked}» is not on the picture");
            Environment.ExitCode = 1;
        }

        return found;
    }

    private static bool Says(DependencyObject part, string words) =>
        part is TextBlock text ? Whole(text).Contains(words, StringComparison.CurrentCultureIgnoreCase)
        : part is Head head ? head.Text.Contains(words, StringComparison.CurrentCultureIgnoreCase)
        : part is TextBox box ? box.Text.Contains(words, StringComparison.CurrentCultureIgnoreCase)
        : part is FrameworkElement { ToolTip: string tip } && tip.Contains(words, StringComparison.CurrentCultureIgnoreCase);

    private static string Whole(TextBlock text) =>
        text.Inlines.Count == 0 ? text.Text : string.Concat(text.Inlines.OfType<Run>().Select(run => run.Text));

    private static IEnumerable<DependencyObject> Up(DependencyObject part)
    {
        for (DependencyObject? at = part; at is not null; at = VisualTreeHelper.GetParent(at))
        {
            yield return at;
        }
    }

    /// Lets the clock of the animations run for a while.
    internal static void Pump(TimeSpan time)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer(time, DispatcherPriority.Background, (_, _) => frame.Continue = false, Dispatcher.CurrentDispatcher);
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    /// The focus style over its control, as the adorner WPF puts there itself.
    private sealed class Ring : Adorner
    {
        private readonly Control _look;

        public Ring(UIElement control, Style style)
            : base(control)
        {
            _look = new Control { Style = style, IsHitTestVisible = false };
            AddVisualChild(_look);
            IsHitTestVisible = false;
        }

        protected override int VisualChildrenCount => 1;

        protected override Visual GetVisualChild(int index) => _look;

        protected override Size MeasureOverride(Size constraint)
        {
            _look.Measure(AdornedElement.RenderSize);
            return AdornedElement.RenderSize;
        }

        protected override Size ArrangeOverride(Size final)
        {
            _look.Arrange(new Rect(AdornedElement.RenderSize));
            return final;
        }
    }
}
