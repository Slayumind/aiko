using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core.Series;

namespace Aiko.App;

/// A settings page with keys of its own (D-558).
public interface IKeyedPage
{
    PageKeys Keys { get; }
}

/// The keys of one settings page (D-558). A button of the page is a pair «key action» at the right
/// of its block: a click on the pair or its key while the page is open does the action. A red pair
/// opens a question under its block, a red strip; while it is open the keys line of the settings
/// asks for Space held half a second or Esc. The window hands every key down here (SettingsPanel.Key).
public sealed class PageKeys
{
    private readonly Dictionary<(Key, ModifierKeys), List<(FrameworkElement Pair, Action Run)>> _keys = [];

    /// The question open now, or null.
    public SettingsQuestion? Asking { get; private set; }

    /// What Esc stops on the page before it closes the settings, as a sign-in in the browser.
    public Action? Stop
    {
        get;
        set
        {
            field = value;
            Changed?.Invoke();
        }
    }

    /// A question opened or closed: the keys line follows.
    public event Action? Changed;

    /// A pair for the right of a block. Its key, from the input map (D-567), works while the pair
    /// is in sight. Several blocks may give the same key, as Enter of each step of the checklist:
    /// the one in sight answers, and of two in sight the one made last. A closed pair takes no key:
    /// another pair of the page may answer to it meanwhile, as Del of a chosen folder does.
    public FrameworkElement Pair(KeyPair pair, Action run)
    {
        var drawn = KeysLine.Pair(new KeyAction(pair, () => RunIfOpen(pair, run)));
        if (pair.Tone != KeyTone.Closed && InputKeys.KeyOf(pair.Key) is { } key)
        {
            if (!_keys.TryGetValue(key, out var pairs))
            {
                _keys[key] = pairs = [];
            }

            pairs.Add((drawn, () => RunIfOpen(pair, run)));
        }

        return drawn;
    }

    /// Opens a question under its block; another one open closes.
    public void Ask(SettingsQuestion question)
    {
        if (Asking is { } open && open != question)
        {
            open.Close();
        }

        Asking = question;
        question.Open();
        question.BringIntoView();
        Changed?.Invoke();
    }

    /// Esc: the question closes and nothing happens.
    public void Cancel()
    {
        if (Asking is not { } open)
        {
            return;
        }

        open.Close();
        Asking = null;
        Changed?.Invoke();
    }

    /// The red pair of the keys line went down or up, as Enter does.
    public void Press() => Asking?.Press();

    public void Release() => Asking?.Release();

    /// A key went down anywhere in the window. True when the page took it.
    public bool KeyDown(KeyEventArgs e)
    {
        var key = InputKeys.Pressed(e);
        if (Asking is not null)
        {
            if (InputKeys.IsKey(key, InputAction.Hold))
            {
                Press();
                return true;
            }

            if (InputKeys.IsKey(key, InputAction.Back))
            {
                Cancel();
                return true;
            }

            return false;
        }

        // Letters and Del belong to a field somebody types in.
        if (Keyboard.FocusedElement is TextBox or PasswordBox || e.IsRepeat)
        {
            return false;
        }

        if (!_keys.TryGetValue((key, Keyboard.Modifiers), out var pairs))
        {
            return false;
        }

        // A pair drawn before and taken off the page goes; of those in sight the one made last
        // answers. A pair is put on the page as soon as it is made, so none is lost here.
        pairs.RemoveAll(bound => bound.Pair.Parent is null);
        if (pairs.LastOrDefault(bound => bound.Pair.IsVisible) is not { Pair: not null } found)
        {
            return false;
        }

        found.Run();
        return true;
    }

    public bool KeyUp(KeyEventArgs e)
    {
        if (Asking is null || !InputKeys.IsKey(e.Key, InputAction.Hold))
        {
            return false;
        }

        Release();
        return true;
    }

    /// A pair that is not open yet does nothing.
    private static void RunIfOpen(KeyPair pair, Action run)
    {
        if (pair.Tone != KeyTone.Closed)
        {
            run();
        }
    }

    /// A question has been answered: it closes, unless it stays to say what happens now.
    internal void Answered(SettingsQuestion question)
    {
        if (Asking == question)
        {
            Asking = null;
            Changed?.Invoke();
        }
    }
}

/// The question before a delete or a reset in the settings (D-558): a red strip under its block,
/// with the caption of its step, the words of what goes and what stays, and the tick boxes the
/// question had before. Space held half a second runs the step.
public sealed class SettingsQuestion : ContentControl
{
    private readonly PageKeys _keys;
    private readonly HoldStrip _strip;

    /// verb: the step in the words of the keys line, «начать заново».
    public SettingsQuestion(PageKeys keys, string verb, string words, params string[] names)
    {
        _keys = keys;
        Verb = verb;
        _strip = new HoldStrip(words, names) { Caption = SettingsKeys.Caption(verb) };
        _strip.Confirmed += OnConfirmed;
        Content = _strip;
        Margin = new Thickness(0, 10, 0, 6);
        Focusable = false;
        Visibility = Visibility.Collapsed;
    }

    /// The step in the words of the keys line.
    public string Verb { get; }

    /// The hold ended: the step is to be done.
    public event Action? Confirmed;

    /// Raised as the question opens, to fill its words and boxes as things stand now.
    public event Action? Opening;

    /// After the step the strip stays and says what happens, as removing Aiko does.
    public bool StaysAfter { get; set; }

    public bool IsOpen => Visibility == Visibility.Visible;

    public void SetWords(string words, params string[] names) => _strip.SetWords(words, names);

    /// A tick box or a line under the words.
    public void Add(UIElement part) => _strip.Add(part);

    /// Opens through the keys of the page, so the keys line follows.
    public void Ask() => _keys.Ask(this);

    internal void Open()
    {
        Opening?.Invoke();
        Visibility = Visibility.Visible;
    }

    internal void Close()
    {
        _strip.Release();
        Visibility = Visibility.Collapsed;
    }

    internal void Press() => _strip.Press();

    internal void Release() => _strip.Release();

    private void OnConfirmed()
    {
        _keys.Answered(this);
        if (!StaysAfter)
        {
            Visibility = Visibility.Collapsed;
        }

        Confirmed?.Invoke();
    }
}

/// The parts the pages put together: a block on the left and its pairs on the right.
static class PageLines
{
    private static string Home => ThisComputer.Home;

    /// A folder the way people read it: ~\.claude-work rather than the whole path.
    public static string ShortPath(string folder) =>
        folder.StartsWith(Home, StringComparison.OrdinalIgnoreCase) ? "~" + folder[Home.Length..] : folder;

    /// A folder inside a sentence: short, and kept on one line, because a line that breaks at the
    /// hyphen of «office-kodiaks» or at a slash reads as two words. A word joiner around each of
    /// them does it.
    public static string PathInText(string folder) =>
        string.Concat(ShortPath(folder).Select(c => c is '-' or '\\' or '/' ? "\u2060" + c + "\u2060" : c.ToString()));

    /// The room between two pairs at the right of a block.
    public const double PairGap = 20;

    /// A line of a page: the words on the left, the pairs on the right, at the top of the words.
    public static DockPanel Line(UIElement left, params FrameworkElement[] pairs)
    {
        var line = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 4, 0, 4) };
        var right = Pairs(pairs);
        DockPanel.SetDock(right, Dock.Right);
        line.Children.Add(right);
        if (left is FrameworkElement words)
        {
            words.Margin = new Thickness(0, 0, 16, 0);
            words.VerticalAlignment = VerticalAlignment.Top;
        }

        line.Children.Add(left);
        return line;
    }

    /// Pairs side by side, 20 apart.
    public static StackPanel Pairs(params FrameworkElement[] pairs)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
        foreach (var pair in pairs)
        {
            pair.VerticalAlignment = VerticalAlignment.Top;
            pair.Margin = new Thickness(row.Children.Count > 0 ? PairGap : 0, 0, 0, 0);
            row.Children.Add(pair);
        }

        return row;
    }

    /// A tick box of a question with a quiet line under its words, as the questions had before.
    public static CheckBox Tick(string words, FrameworkElement? under = null)
    {
        var text = new StackPanel();
        text.Children.Add(new TextBlock { Text = words, TextWrapping = TextWrapping.Wrap, Foreground = Tokens.Brush("Ink") });
        if (under is not null)
        {
            text.Children.Add(under);
        }

        return new CheckBox
        {
            Style = SettingsStyles.Of("Tick"),
            Content = text,
            Margin = new Thickness(0, 8, 0, 0),
        };
    }

    /// A quiet line under the words of a tick box.
    public static TextBlock Under(string words) => new()
    {
        Text = words,
        Style = SettingsStyles.Of("RowHint"),
        Foreground = Tokens.Brush("QuietText"),
        Margin = new Thickness(0, 2, 0, 0),
    };
}

/// The styles of Controls.xaml for parts made in code before they sit in a page.
static class SettingsStyles
{
    private static readonly ResourceDictionary Controls = new()
    {
        Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Controls.xaml", UriKind.Absolute),
    };

    public static Style Of(string key) => (Style)Controls[key];
}
