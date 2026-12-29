using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Aiko.Core.Series;

namespace Aiko.App;

/// A pair of the keys line and what it does. Run is the action of the key. For a pair that Holds,
/// Run starts the hold when the mouse goes down on it and Release ends it when the mouse goes up,
/// as the key down and the key up do.
sealed record KeyAction(KeyPair Pair, Action Run, Action? Release = null);

/// The keys line at the bottom of a screen or a window (DESIGN, «Строка клавиш»): a hairline over
/// it, then the pairs «key verb» 16 px apart, the key muted and the verb quiet. Ready is ink,
/// Closed keeps its key as any key and only its verb stands at 45 %, Danger is red always. Every pair is a button: a click does what its key
/// does, and under the mouse the pair grows brighter with the one fade. The line never wraps; a pair
/// that does not fit is left out whole, with the ones after it (WholeRow), never cut in a word. The
/// pairs of the window, the search and the fold of the column (KeyPairs.OfWindow), keep their place at
/// the right end, so a narrow window loses the pairs of the screen before them instead.
///
///     var keys = new KeysLine();
///     keys.Show([new KeyAction(KeyPairs.Search, OpenSearch), new KeyAction(KeyPairs.Cancel, Back)]);
///     DockPanel.SetDock(keys, Dock.Bottom);
sealed class KeysLine : DockPanel
{
    public static readonly double BarHeight = Tokens.Get<double>("KeysBar");

    /// The room between two pairs, and between a key and its verb.
    public static readonly double PairGap = Tokens.Get<double>("KeysPairGap");
    public static readonly double KeyGap = Tokens.Get<double>("KeysKeyGap");

    /// The verb of a pair that is not open yet.
    public static double ClosedOpacity => Tokens.Get<double>("OffOpacity");

    private readonly WholeRow _pairs = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _end = new() { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _said = new() { VerticalAlignment = VerticalAlignment.Center };
    private IReadOnlyList<KeyAction> _shown = [];

    /// The pairs of the line now, for a check.
    internal IEnumerable<KeyPair> PairsForCheck => _shown.Select(action => action.Pair);

    /// The pairs the screen asked for, and those of a panel over it that stand in their place.
    private IReadOnlyList<KeyAction> _asked = [];
    private IReadOnlyList<KeyAction>? _over;

    public KeysLine()
    {
        Height = BarHeight;
        Background = Tokens.Brush("Background");
        ClipToBounds = true;
        LastChildFill = true;
        OpenQuestion.SetAnswers(this, true);
        var rule = new Rule { OnFirstPixel = true };
        SetDock(rule, Dock.Top);
        Children.Add(rule);
        var gutter = Tokens.Get<double>("PageGutter");
        var row = new DockPanel { LastChildFill = true };
        SetDock(_said, Dock.Right);
        row.Children.Add(_said);
        SetDock(_end, Dock.Right);
        row.Children.Add(_end);
        row.Children.Add(_pairs);
        Children.Add(new Border { Padding = new Thickness(gutter, 0, gutter, 0), Child = row });
    }

    /// The pairs as they are now: the line is drawn anew. A key stands in it once: of two pairs
    /// with one key the first is kept, so the line never offers a pair its key cannot reach.
    public void Show(IReadOnlyList<KeyAction> actions)
    {
        _asked = actions;
        Draw(_over ?? actions);
    }

    /// A word the screen says at the right end of the line for a moment, such as «Saved» (.kl-said).
    /// It stays when the pairs change.
    public UIElement? Said
    {
        get => _said.Child;
        set => _said.Child = value;
    }

    /// A panel over the screen takes the line while it is open: its pairs stand alone, and the pairs
    /// the screen asked for come back when it closes (null).
    public void Over(IReadOnlyList<KeyAction>? actions)
    {
        _over = actions;
        Draw(_over ?? _asked);
    }

    private void Draw(IReadOnlyList<KeyAction> actions)
    {
        actions = Once(actions);
        _shown = actions;
        _pairs.Children.Clear();
        _end.Children.Clear();
        foreach (var action in actions)
        {
            var pair = Pair(action);
            if (KeyPairs.OfWindow(action.Pair))
            {
                pair.Margin = new Thickness(PairGap, 0, 0, 0);
                _end.Children.Add(pair);
                continue;
            }

            if (_pairs.Children.Count > 0)
            {
                pair.Margin = new Thickness(PairGap, 0, 0, 0);
            }

            _pairs.Children.Add(pair);
        }
    }

    /// A key went down on the screen of the line: the open pair with this key runs, the one the
    /// person reads, so a key does what its pair says and nothing the line does not offer (D-609).
    /// A held pair is left to the screen that holds it. True when a pair ran.
    public bool Press(KeyEventArgs e)
    {
        var pressed = (InputKeys.Pressed(e), InputKeys.Held);
        foreach (var action in _shown)
        {
            if (action.Pair.Tone != KeyTone.Closed && !action.Pair.Holds && InputKeys.KeyOf(action.Pair) == pressed)
            {
                action.Run();
                return true;
            }
        }

        return false;
    }

    /// The pairs with each key once, the first of each kept.
    public static IReadOnlyList<KeyAction> Once(IEnumerable<KeyAction> actions)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        return [.. actions.Where(action => seen.Add(action.Pair.Key))];
    }

    /// One pair as a button with no frame: the key and the verb, in the tones of the pair. With no key
    /// it is the verb alone: a click runs it, while a field beside it takes the letters.
    public static FrameworkElement Pair(KeyAction action)
    {
        var (keyTone, verbTone, hoverTone) = Tones(action.Pair.Tone);
        var key = Ink(keyTone);
        var verb = Ink(verbTone);
        var keyText = Widgets.Text(action.Pair.Key, "TextSmall", keyTone, FontWeights.Normal);
        keyText.Foreground = key;
        var verbText = Widgets.Text(action.Pair.Verb, "TextSmall", verbTone, FontWeights.Normal);
        verbText.Foreground = verb;
        verbText.Margin = new Thickness(action.Pair.Key.Length == 0 ? 0 : KeyGap, 0, 0, 0);
        verbText.Opacity = action.Pair.Tone == KeyTone.Closed ? ClosedOpacity : 1;
        var row = new StackPanel { Orientation = Orientation.Horizontal, Children = { keyText, verbText } };

        var pair = new Border
        {
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Child = row,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Widgets.FadeOnHover(pair, key, keyTone, hoverTone);
        Widgets.FadeOnHover(pair, verb, verbTone, hoverTone);
        Wire(pair, action);
        return pair;
    }

    /// The key, the verb and the hover of each tone: under the mouse both take the hover tone.
    private static (string Key, string Verb, string Hover) Tones(KeyTone tone) => tone switch
    {
        KeyTone.Ready => ("Ink", "Ink", "Ink"),
        KeyTone.Danger => ("Destructive", "Destructive", "DestructiveLight"),
        _ => ("Muted", "QuietText", "Ink"),
    };

    /// A brush of the pair's own, so its hover can fade it.
    private static SolidColorBrush Ink(string tone) => new(((SolidColorBrush)Tokens.Brush(tone)).Color);

    /// A plain pair runs on the click; a held one starts on the press and ends when the mouse goes
    /// up.
    private static void Wire(Border pair, KeyAction action)
    {
        if (!action.Pair.Holds)
        {
            pair.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                action.Run();
            };
            return;
        }

        pair.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            pair.CaptureMouse();
            action.Run();
        };

        // The hold ends when the mouse goes up, on the pair or beside it: the capture keeps it here.
        // A window that could not take the mouse ends the hold on the pair itself.
        pair.MouseLeftButtonUp += (_, _) =>
        {
            if (pair.IsMouseCaptured)
            {
                pair.ReleaseMouseCapture();
            }
            else
            {
                action.Release?.Invoke();
            }
        };
        pair.LostMouseCapture += (_, _) => action.Release?.Invoke();
    }
}
