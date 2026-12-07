using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The page of a card or a release window (mock-cw2, mock-rw2, D-553): the bar with «Aiko · card»
/// and the cross, the document that scrolls, and at the bottom the keys line with its actions. Del
/// puts the red strip over the keys line (D-552); held Enter or the held red pair deletes, Esc
/// takes the strip away. The core says which pairs the line has (DocumentKeys); the page runs them.
abstract class OfficeDocumentPage : Grid, IOfficePage
{
    /// The bar of a document window, without its line.
    public const double BarHeight = 42;

    /// The width of the thin scroll bar with its room on both sides (ThinScrollBar, QuietScroll).
    private const double ScrollBarRoom = 12;

    /// The pause between two divisions that light up in the moment of done or ship.
    private static readonly TimeSpan MomentStep = TimeSpan.FromMilliseconds(160);

    private readonly TextBlock _where = Text("", "TextSmall", "QuietText", FontWeights.Normal);
    private readonly ScrollViewer _scroll = new() { Style = OfficeParts.StyleOf("QuietScroll"), Focusable = false };
    private readonly Border _stripSlot = new() { Margin = new Thickness(OfficeParts.Gutter, 14, OfficeParts.Gutter, 14), Visibility = Visibility.Collapsed };
    private readonly KeysLine _keys = new();
    private HoldStrip? _strip;
    private DispatcherTimer? _moment;

    protected OfficeDocumentPage(OfficeScene scene, Action close)
    {
        Scene = scene;
        CloseWindow = close;
        Background = Tokens.Brush("Background");

        var page = new DockPanel();
        var bar = Bar();
        DockPanel.SetDock(bar, Dock.Top);
        page.Children.Add(bar);
        DockPanel.SetDock(_keys, Dock.Bottom);
        page.Children.Add(_keys);
        DockPanel.SetDock(_stripSlot, Dock.Bottom);
        page.Children.Add(_stripSlot);
        _scroll.Content = Body;
        _scroll.ScrollChanged += (_, _) => KeepColumn();
        page.Children.Add(_scroll);
        Children.Add(page);
    }

    protected OfficeScene Scene { get; }

    protected Action CloseWindow { get; }

    /// The parts of the document, from the title down: 18 from the bar, 20 from the sides.
    protected StackPanel Body { get; } = new() { Margin = new Thickness(OfficeParts.Gutter, 18, OfficeParts.Gutter, 16) };

    /// The red strip asks before a delete.
    protected bool Deleting => _strip is not null;

    public abstract string WindowTitle { get; }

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
    /// A letter with Ctrl, Shift or Alt does nothing: Ctrl+S must not ship a release. Ctrl+Del is the
    /// one pair with a modifier.
    public bool PressKey(Key key, ModifierKeys modifiers, bool repeat, bool typing)
    {
        if (typing || (modifiers != ModifierKeys.None && !IsCtrlDelete(key, modifiers)))
        {
            return false;
        }

        if (OwnKey(key))
        {
            return true;
        }

        var name = NameOf(key);
        if (name is null || DocumentKeys.ActionOf(Keys(), name) is not { } action)
        {
            return false;
        }

        // A held key repeats: the hold goes on, and nothing else happens twice.
        if (!repeat || action == DocumentAction.DeleteForever)
        {
            Run(action);
        }

        return true;
    }

    /// Enter went up: a hold that has not lasted its two seconds ends with nothing done.
    public void ReleaseKey(Key key)
    {
        if (key == Key.Enter)
        {
            _strip?.Release();
        }
    }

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

    /// Runs an action of the page: the session, a tick, done or ship, the deck.
    protected abstract void Do(DocumentAction action);

    /// The words of the strip and the name drawn in ink in them, or null when nothing can go.
    protected abstract (string Text, string Name)? StripWords();

    protected abstract void DeleteForever();

    /// A key of the page itself, not of the keys line: ↑ and ↓ move the current line, C writes a
    /// comment.
    protected virtual bool OwnKey(Key key) => false;

    /// What the bar says: «Aiko · карточка».
    protected void Where(string words) => _where.Text = words;

    protected void ShowKeys() =>
        _keys.Show([.. Keys().Select(key => new KeyAction(key.Pair, () => Press(key), key.Pair.Holds ? () => _strip?.Release() : null))]);

    /// Keeps the current line in sight after ↑ and ↓.
    protected static void BringIntoSight(FrameworkElement? line) => line?.BringIntoView();

    /// The moment of done or ship (mock-judge, mock-rw2): the divisions of the bar light up one by
    /// one, 160 ms apart. Without motion they are lit at once. show draws the bar with so many lit.
    protected void LightOneByOne(int count, Action<int> show)
    {
        _moment?.Stop();
        if (!Motion.IsOn || count == 0)
        {
            show(count);
            return;
        }

        var lit = 0;
        show(lit);
        _moment = new DispatcherTimer(DispatcherPriority.Render) { Interval = MomentStep };
        _moment.Tick += (_, _) =>
        {
            show(++lit);
            if (lit >= count)
            {
                _moment.Stop();
            }
        };
        _moment.Start();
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
            case DocumentAction.Cancel:
                CancelDelete();
                break;
            case DocumentAction.Close:
                CloseWindow();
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

    /// The thin scroll bar takes a column of its own: while it shows, the document gives it the room
    /// of its right edge, so the lines wrap where they would without it.
    private void KeepColumn()
    {
        var bar = _scroll.ComputedVerticalScrollBarVisibility == Visibility.Visible ? ScrollBarRoom : 0;
        var margin = Body.Margin;
        if (margin.Right != OfficeParts.Gutter - bar)
        {
            Body.Margin = new Thickness(margin.Left, margin.Top, OfficeParts.Gutter - bar, margin.Bottom);
        }
    }

    /// The bar: where the window is from on the left, the cross on the right. It is also the
    /// title bar the window is dragged by.
    private FrameworkElement Bar()
    {
        _where.Margin = new Thickness(OfficeParts.Gutter, 0, 14, 0);
        var cross = IconAction(Marks.WindowClose(), Strings.OfficeCardCloseTip, () => CloseWindow(), ActionSize.Title);
        var row = new DockPanel { LastChildFill = true, Height = BarHeight };
        DockPanel.SetDock(cross, Dock.Right);
        row.Children.Add(cross);
        row.Children.Add(_where);

        var bar = new DockPanel();
        var line = new Rule();
        DockPanel.SetDock(line, Dock.Bottom);
        bar.Children.Add(line);
        bar.Children.Add(row);
        return bar;
    }

    /// Ctrl+Del takes the current item or criterion out.
    protected static bool IsCtrlDelete(Key key, ModifierKeys modifiers) => key == Key.Delete && modifiers == ModifierKeys.Control;

    /// The name of a key as the keys line writes it. Keys are places on the keyboard, so D, S and A
    /// are the same keys in a Russian layout: в, ы and ф.
    private static string? NameOf(Key key) => key switch
    {
        Key.Enter => "Enter",
        Key.Space => "Space",
        Key.D => "D",
        Key.S => "S",
        Key.A => "A",
        Key.Delete => "Del",
        _ => null,
    };
}
