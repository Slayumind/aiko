using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core.Series;

namespace Aiko.App;

/// The question the window asks now, before a delete or a close. It holds the window until it is
/// answered (Keyline, «Danger»): a press beside it, Tab or any other key changes nothing. What still
/// works is the question itself, the pairs that answer it, the buttons of the window and the scroll,
/// so the safe answer is always at hand. A question that is not in sight holds nothing; one scrolled
/// away comes back with the first press it keeps, so the window does not look frozen.
///
///     OpenQuestion.Take(strip);      // it came into sight
///     OpenQuestion.Leave(strip);     // it was answered, or went
///
/// HoldStrip and the row of a session that asks «close?» do it themselves. A real terminal is a window
/// of its own that WPF does not hear: WindowKeys asks Holds before a press or a key reaches it.
static class OpenQuestion
{
    /// A part whose presses still work while a question is open: a keys line, the buttons of the window.
    public static readonly DependencyProperty AnswersProperty = DependencyProperty.RegisterAttached(
        "Answers", typeof(bool), typeof(OpenQuestion), new PropertyMetadata(false));

    /// The questions that wait, the last one asked at the end: Aiko may ask about stopping the agents
    /// while a card asks about its delete.
    private static readonly List<FrameworkElement> Asked = [];

    /// The button whose press was kept from the page: it does not hear the same button go up either.
    private static MouseButton? Kept;

    /// The window is the first to hear a press or a key, and its class hears it before any screen.
    static OpenQuestion()
    {
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseDownEvent, new MouseButtonEventHandler(OnPress));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewMouseUpEvent, new MouseButtonEventHandler(OnLift));
        EventManager.RegisterClassHandler(typeof(Window), UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnKey));
    }

    public static bool GetAnswers(DependencyObject part) => (bool)part.GetValue(AnswersProperty);

    public static void SetAnswers(DependencyObject part, bool value) => part.SetValue(AnswersProperty, value);

    /// The question came into sight. A field with the caret gives the keys up: Space and Esc would be
    /// letters there.
    public static void Take(FrameworkElement place)
    {
        Asked.Remove(place);
        Asked.Add(place);
        if (Keyboard.FocusedElement is TextBoxBase or System.Windows.Controls.PasswordBox
            && Window.GetWindow((DependencyObject)Keyboard.FocusedElement) == Window.GetWindow(place))
        {
            place.Focus();
        }
    }

    /// The question was answered or went away.
    public static void Leave(FrameworkElement place) => Asked.Remove(place);

    internal static int CountForCheck => Asked.Count;

    /// Whether a question of this window waits for its answer.
    public static bool Holds(Window? window) => In(window) is not null;

    private static FrameworkElement? In(Window? window) =>
        window is null ? null : Asked.LastOrDefault(place => place.IsVisible && Window.GetWindow(place) == window);

    /// Whether the window may hear a key while a question is open: the held key and Esc answer it, and
    /// a key with Alt belongs to Windows, as Alt+F4 does.
    public static bool Passes(Key key, ModifierKeys modifiers) =>
        modifiers.HasFlag(ModifierKeys.Alt)
        || InputKeys.IsModifier(key)
        || (modifiers == ModifierKeys.None && (InputKeys.IsKey(key, InputAction.Hold) || InputKeys.IsKey(key, InputAction.Back)));

    private static void OnPress(object sender, MouseButtonEventArgs e)
    {
        Kept = null;
        if (In((Window)sender) is { } question && !Reaches(e.OriginalSource as DependencyObject, question))
        {
            Kept = e.ChangedButton;
            e.Handled = true;
            question.BringIntoView();
        }
    }

    private static void OnLift(object sender, MouseButtonEventArgs e)
    {
        if (Kept == e.ChangedButton)
        {
            Kept = null;
            e.Handled = true;
        }
    }

    private static void OnKey(object sender, KeyEventArgs e)
    {
        if (In((Window)sender) is { } question && !Passes(InputKeys.Pressed(e), InputKeys.Held))
        {
            e.Handled = true;
            question.BringIntoView();
        }
    }

    /// Whether a press lands on the question, on a part that answers it, or on a scroll bar.
    private static bool Reaches(DependencyObject? pressed, FrameworkElement question)
    {
        for (var part = pressed; part is not null; part = part is Visual ? VisualTreeHelper.GetParent(part) : LogicalTreeHelper.GetParent(part))
        {
            if (part == question || part is ScrollBar || GetAnswers(part))
            {
                return true;
            }
        }

        return false;
    }
}
