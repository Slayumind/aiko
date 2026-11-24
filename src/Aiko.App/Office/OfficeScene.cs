using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core.Office;

namespace Aiko.App;

/// The screens of the Office (D-468, D-473).
enum OfficePage
{
    /// The register of all decks: the first screen (D-475).
    Decks,

    /// One deck: three columns of statuses, cards grouped by releases (D-477).
    Deck,

    /// Today, Tomorrow and later this week (D-492).
    Focus,

    /// This month, next month and later (D-482).
    Roadmap,

    /// The archive of all decks of the environment (D-485).
    Archive,
}

/// Where the Office is: a screen, the deck of the Deck screen, and the release to show first.
sealed record OfficePlace(OfficePage Page, string? Deck = null, int? Release = null);

/// One screen of the Office. It draws itself from the store of the scene, and draws itself again
/// when the Office changes, by the window or by an agent.
abstract class OfficeView
{
    protected OfficeView(OfficeScene scene) => Scene = scene;

    protected OfficeScene Scene { get; }

    protected OfficeStore Store => Scene.Store;

    public abstract FrameworkElement Root { get; }

    /// Draws the screen again from the store. Keeps the scroll and what is selected when it can.
    public abstract void Refresh();
}

/// The Office inside the terminal window, on the place of the list and the terminal, as the
/// settings are (D-468). It shows the Office of the environment whose pill is chosen. The way back is
/// the lit Office button, a pill or Esc. Over every screen stands one line when the files are
/// in trouble (OfficeStore.Trouble): the screens do not each say it.
sealed class OfficeScene : Border
{
    private readonly Stack<OfficePlace> _back = new();
    private readonly DockPanel _frame = new();
    private readonly Border _trouble = new() { Visibility = Visibility.Collapsed };
    private OfficeView? _view;

    /// The refusal of the last change on a screen without a header of its own, until the next
    /// change or another screen.
    private string? _said;

    public OfficeScene(OfficeStore store, OfficePlace? place = null)
    {
        Store = store;
        Background = Tokens.Brush("Background");
        Focusable = true;
        FocusVisualStyle = null;
        DockPanel.SetDock(_trouble, Dock.Top);
        _frame.Children.Add(_trouble);
        Child = _frame;
        Store.Changed += () =>
        {
            _view?.Refresh();
            ShowTrouble();
        };
        Store.Watch();
        Place = place ?? new OfficePlace(OfficePage.Decks);
        ShowPlace();
        PreviewMouseDown += (_, e) =>
        {
            // The side button "back" of a mouse goes back a screen, as in a browser.
            if (e.ChangedButton == MouseButton.XButton1 && CanGoBack)
            {
                e.Handled = true;
                Back();
            }
        };
    }

    public OfficeStore Store { get; }

    public OfficePlace Place { get; private set; }

    public bool CanGoBack => _back.Count > 0;

    /// A card is to be opened in its own window (D-479).
    public event Action<int>? CardAsked;

    /// A session is to be started for a card: in the folder of its deck, on its release (D-481, D-497).
    public event Action<int>? SessionAsked;

    public void Go(OfficePlace place)
    {
        if (place == Place)
        {
            _view?.Refresh();
            return;
        }

        _back.Push(Place);
        Place = place;
        ShowPlace();
    }

    public void Back()
    {
        if (_back.TryPop(out var place))
        {
            Place = place;
            ShowPlace();
        }
    }

    public void OpenCard(int number) => CardAsked?.Invoke(number);

    public void StartSession(int number) => SessionAsked?.Invoke(number);

    /// A release or a goal is to be opened in its own window (D-515).
    public event Action<int>? ReleaseAsked;

    /// The window of a new release is to open, in this deck or in one chosen in the window.
    public event Action<string?>? NewReleaseAsked;

    /// A session is to be started for a release: in the folder of its deck, with the agent told to
    /// take its next card.
    public event Action<int>? ReleaseSessionAsked;

    public void OpenRelease(int number) => ReleaseAsked?.Invoke(number);

    public void NewRelease(string? deck) => NewReleaseAsked?.Invoke(deck);

    public void StartReleaseSession(int number) => ReleaseSessionAsked?.Invoke(number);

    /// A session in the Office folder is to start with "plan the day": the agent reads both
    /// environments and proposes the day with its tool (D-469, D-484).
    public event Action? PlanDayAsked;

    public void PlanDay() => PlanDayAsked?.Invoke();

    /// One change by the person on a screen without a place of its own for words (Focus, the
    /// roadmap, the archive): a refusal is said in the line over the screen until the next change.
    public OfficeResult Change(Func<OfficeData, OfficeResult> change)
    {
        var result = Store.Change(change);
        Say(OfficeLook.Refusal(result));
        return result;
    }

    /// The same for a change that moves cards between the Office and its archive.
    public OfficeBookResult ChangeBook(Func<OfficeBook, OfficeBookResult> change)
    {
        var result = Store.ChangeBook(change);
        Say(OfficeLook.Refusal(result));
        return result;
    }

    /// The scene goes off screen: the watch of the folder goes with it.
    public void Leave() => Store.Dispose();

    private void Say(string? words)
    {
        _said = words;
        ShowTrouble();
    }

    private void ShowPlace()
    {
        _said = null;
        _view = Place.Page switch
        {
            OfficePage.Deck => new OfficeDeckView(this, Place.Deck ?? "", Place.Release),
            OfficePage.Focus => new OfficeFocusView(this),
            OfficePage.Roadmap => new OfficeRoadmapView(this),
            OfficePage.Archive => new OfficeArchiveView(this),
            _ => new OfficeDecksView(this),
        };
        _view.Refresh();
        if (_frame.Children.Count > 1)
        {
            _frame.Children.RemoveAt(1);
        }

        _frame.Children.Add(_view.Root);
        ShowTrouble();
        if (Motion.IsOn)
        {
            _view.Root.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, Motion.Expand) { EasingFunction = Motion.Standard });
        }
    }

    /// The words of the trouble in the colour of waiting, the page gutter on both sides, a
    /// hairline under them. Gone when the files are well again. Without trouble the line says the
    /// refusal of the last change, if a screen gave one.
    private void ShowTrouble()
    {
        if ((Store.Trouble ?? _said) is not { } words)
        {
            _trouble.Visibility = Visibility.Collapsed;
            _trouble.Child = null;
            return;
        }

        var text = Widgets.Text(words, "TextSmall", "Caution", FontWeights.Normal);
        text.TextWrapping = TextWrapping.Wrap;
        var line = new DockPanel();
        var rule = new Rule();
        DockPanel.SetDock(rule, Dock.Bottom);
        line.Children.Add(rule);
        line.Children.Add(new Border { Padding = new Thickness(OfficeParts.Gutter, 8, OfficeParts.Gutter, 8), Child = text });
        _trouble.Child = line;
        _trouble.Visibility = Visibility.Visible;
    }
}
