using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// A card or a release in the panel at the right of a screen (mock-go, D-579), in place of the
/// window it had (mock-cw2, mock-rw2, D-553): «Aiko · card» on top, then the document; the panel
/// scrolls it. The page has no keys line of its own: the screen shows its pairs in the one keys
/// line of the window (KeyActions) and hands it its keys (PressKey). ↑↓ go back to the screen,
/// which selects the neighbour row (Stepped, D-585). Del puts the red strip at the
/// top of the page (D-552); held Space or the held red pair deletes, Esc takes the strip away. The
/// core says which pairs the line has (DocumentKeys); the page runs them.
abstract class OfficeDocumentPage : Grid
{

    private readonly TextBlock _where = Text("", "TextSmall", "QuietText", FontWeights.Normal);
    private readonly Border _stripSlot = new() { Margin = new Thickness(0, 12, 0, 4), Visibility = Visibility.Collapsed };
    private HoldStrip? _strip;

    /// The green strip of a held step, the ship of a release, while the key is down (D-591).
    private HoldStrip? _held;
    private DispatcherTimer? _moment;

    protected OfficeDocumentPage(IDocumentHost scene, Action close)
    {
        Scene = scene;
        CloseWindow = close;
        var page = new StackPanel { Margin = OfficeParts.PanelInset };
        page.Children.Add(_where);
        page.Children.Add(_stripSlot);
        page.Children.Add(Body);
        Children.Add(page);

        // A held Space ends when it goes up anywhere on the screen.
        void Up(object sender, KeyEventArgs e) => ReleaseKey(e.Key);
        Loaded += (_, _) => Scene.PreviewKeyUp += Up;
        Unloaded += (_, _) => Scene.PreviewKeyUp -= Up;
    }

    /// The page was opened from the words of another one (D-644): Esc goes back to it.
    public bool Followed { get; set; }

    /// The page stands whole in the main zone, with no list beside it (D-595).
    public bool Whole { get; init; }

    /// The card or the release of the page, for a screen that moves it along its row; null for a page
    /// of something else.
    public virtual OfficeWork? Work => null;

    /// Esc with no question open: the screen clears the selection.
    public void Close() => CloseWindow();

    protected IDocumentHost Scene { get; }

    /// The page has nothing to show any more, or Esc closed it: the screen clears the selection.
    protected Action CloseWindow { get; }

    /// The parts of the document, from the title down.
    protected StackPanel Body { get; } = new() { Margin = new Thickness(0, 12, 0, 0) };

    /// The red strip asks before a delete.
    public bool Deleting => _strip is not null;

    /// The pairs of the page changed: the screen draws its keys line again.
    public event Action? KeysChanged;

    /// ↑ (−1) or ↓ (+1): the screen selects the neighbour row, and the page of it takes the panel.
    public event Action<int>? Stepped;

    /// Shift+← (−1) or Shift+→ (+1): the screen moves the card or release along its row (D-588).
    public event Action<int>? Moved;

    /// The pairs of the page for the keys line of the screen, each with what it does.
    public IReadOnlyList<KeyAction> KeyActions =>
        [.. Pairs().Select(key => new KeyAction(key.Pair, () => Press(key), key.Pair.Holds ? ReleaseHolds : null))];

    /// Whether the page is still the one of these: a screen keeps its page while the same card or
    /// release stays selected.
    public abstract bool Shows(OfficeStore store, int? number);

    public abstract void Refresh();

    /// Esc takes the red strip away first.
    public bool CloseQuestion()
    {
        if (_strip is null)
        {
            return false;
        }

        CancelDelete();
        return true;
    }

    /// A key pressed in the window. A field that takes text keeps its keys; the window keeps Esc.
    /// A key is named with its modifiers, so a letter with Ctrl, Shift or Alt finds no pair: Ctrl+S
    /// must not ship a release. Ctrl+Enter to session is the pair with a modifier.
    public bool PressKey(Key key, ModifierKeys modifiers, bool repeat, bool typing)
    {
        if (typing)
        {
            return false;
        }

        if (OwnKey(key))
        {
            return true;
        }

        var name = InputKeys.NameOf(key, modifiers);
        if (name is null || DocumentKeys.ActionOf(Pairs(), name) is not { } action)
        {
            return false;
        }

        // ↑↓ and Shift+←→ repeat as a list does; a held key of another pair does nothing twice.
        if (action == DocumentAction.Neighbor)
        {
            Stepped?.Invoke(InputKeys.Step(key));
        }
        else if (action == DocumentAction.Step)
        {
            Moved?.Invoke(InputKeys.Turn(key));
        }
        else if (!repeat || action == DocumentAction.DeleteForever)
        {
            Run(action);
        }

        return true;
    }

    /// Space went up: a hold that has not lasted its time ends with nothing done.
    public void ReleaseKey(Key key)
    {
        if (InputKeys.IsKey(key, InputAction.Hold))
        {
            ReleaseHolds();
        }
    }

    /// The key or the mouse let go: the red strip empties, and a held step that has not lasted
    /// its time goes away with nothing done.
    private void ReleaseHolds()
    {
        _strip?.Release();
        if (_held is { } held)
        {
            held.Release();
            DropHeld();
        }
    }

    /// Space went down on a step that is held, not pressed: the green strip shows over the page and
    /// fills; held its time, the step is done (D-591).
    private void HoldStep(DocumentAction action)
    {
        if (_held is not null || _strip is not null || HeldWords() is not { } words)
        {
            return;
        }

        _held = HoldStrip.Ready(words.Caption, words.Text, words.Name);
        _held.Confirmed += () =>
        {
            DropHeld();
            Do(action);
        };
        _stripSlot.Child = _held;
        _stripSlot.Visibility = Visibility.Visible;
        _held.Press();
    }

    private void DropHeld()
    {
        _held = null;
        if (_strip is null)
        {
            _stripSlot.Child = null;
            _stripSlot.Visibility = Visibility.Collapsed;
        }
    }

    /// The caption, the words and the name of the green strip of a held step; null for a page
    /// without one.
    protected virtual (string Caption, string Text, string Name)? HeldWords() => null;

    /// The red strip over the keys line, with the words of the core (Del).
    public void AskDelete()
    {
        if (StripWords() is not { } words)
        {
            return;
        }

        _strip = new HoldStrip(words.Text, words.Name);
        _strip.Confirmed += () =>
        {
            CancelDelete();
            DeleteForever();
        };
        _stripSlot.Child = _strip;
        _stripSlot.Visibility = Visibility.Visible;
        ShowKeys();
    }

    /// The pairs of the keys line now, from the core.
    protected abstract IReadOnlyList<DocumentKey> Keys();

    private IReadOnlyList<DocumentKey> Pairs() => Whole ? DocumentKeys.Whole(Keys()) : Followed ? DocumentKeys.Followed(Keys()) : Keys();

    /// A name in the words of the page was clicked (D-644): a card or a decision opens in this panel,
    /// a file in the editor.
    protected void OpenLink(OfficeStore store, OfficeDeck? deck, CardLink link)
    {
        switch (link.Kind)
        {
            case CardLinkKind.Card:
                var number = int.Parse(link.Target, System.Globalization.CultureInfo.InvariantCulture);
                Scene.Follow(this, close => new OfficeCardPage(Scene, store, number, close));
                break;
            case CardLinkKind.Decision:
                Scene.Follow(this, close => new OfficeDecisionPage(Scene, store, deck, link.Target, close));
                break;
            case CardLinkKind.File:
                ShellLinks.Open(link.Line is { } line ? $"{link.Target}:{line}" : link.Target, "");
                break;
        }
    }

    /// Runs an action of the page: the session, done or ship, the deck, a comment, the title.
    protected abstract void Do(DocumentAction action);

    /// The words of the strip and the name drawn in ink in them, or null when nothing can go.
    protected abstract (string Text, string Name)? StripWords();

    protected abstract void DeleteForever();

    /// A key of the page itself, not of the keys line: F puts the cards of a release into today.
    protected virtual bool OwnKey(Key key) => false;

    /// What the bar says: «Aiko · карточка».
    protected void Where(string words) => _where.Text = words;

    protected void ShowKeys() => KeysChanged?.Invoke();

    /// E: the caret goes to the end of the title, as a click there puts it.
    protected static void EditField(TextBox field) => field.Dispatcher.BeginInvoke(() =>
    {
        Keyboard.Focus(field);
        field.CaretIndex = field.Text.Length;
    }, DispatcherPriority.Input);

    /// The moment of done or ship (mock-judge, mock-rw2): the divisions of the bar light up one by
    /// one, 160 ms apart, and faster when there are many (FillMoment). Without motion they are lit at
    /// once. show draws the bar with so many lit. Gives back the moment, for its sound. The count
    /// follows the clock, not the ticks, so a late tick catches up and the light stays with the sound.
    protected FillMoment LightOneByOne(int count, Action<int> show)
    {
        _moment?.Stop();
        var usual = Motion.Screen.TimeSpan.TotalMilliseconds;
        if (!Motion.IsOn || count == 0)
        {
            show(count);
            return FillMoment.Still(usual);
        }

        var moment = new FillMoment(count, usual);
        var lit = 0;
        show(lit);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(moment.StepMs) };
        timer.Tick += (_, _) =>
        {
            var now = moment.LitAt(clock.Elapsed.TotalMilliseconds);
            if (now > lit)
            {
                show(lit = now);
            }

            if (lit >= count)
            {
                timer.Stop();
            }
        };
        _moment = timer;
        timer.Start();
        return moment;
    }

    /// A part with nothing to show takes no room.
    protected static void Fill(Border slot, UIElement? child)
    {
        slot.Child = child;
        slot.Visibility = child is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Press(DocumentKey key)
    {
        if (key.Open)
        {
            Run(key.Action);
        }
    }

    private void Run(DocumentAction action)
    {
        switch (action)
        {
            case DocumentAction.Delete:
                AskDelete();
                break;
            case DocumentAction.DeleteForever:
                _strip?.Press();
                break;
            case DocumentAction.Ship:
                HoldStep(action);
                break;
            case DocumentAction.Cancel:
                CancelDelete();
                break;
            case DocumentAction.Close:
                CloseWindow();
                break;
            case DocumentAction.Neighbor:
                Stepped?.Invoke(1);
                break;
            case DocumentAction.Step:
                Moved?.Invoke(1);
                break;
            default:
                Do(action);
                break;
        }
    }

    private void CancelDelete()
    {
        _strip?.Release();
        _strip = null;
        _stripSlot.Child = null;
        _stripSlot.Visibility = Visibility.Collapsed;
        ShowKeys();
    }
}
