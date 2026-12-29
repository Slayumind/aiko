using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core.Office;
using Aiko.Core.Series;

namespace Aiko.App;

/// A release whole in the main zone (D-595): the same page as in the panel, as wide as the window of
/// a release (760 at most), with its keys along the bottom of the window. Esc goes back to the
/// screen it was opened from.
sealed class OfficeReleaseView : OfficeView
{
    /// The widest the page grows, as the window of a release on the mockups.
    private const double Widest = 760;

    private readonly Grid _root = new() { Background = Tokens.Brush("Background") };
    private readonly StageSplit _split;
    private readonly OfficeReleasePage _page;
    private readonly OfficeStore _store;
    private readonly int _number;

    public OfficeReleaseView(OfficeScene scene, OfficeStore store, int number)
        : base(scene)
    {
        _store = store;
        _number = number;
        _split = new StageSplit(Pane.Plan, scene.Panes);
        _page = (OfficeReleasePage)Wired(new OfficeReleasePage(scene, store, number, null, () => _root.Dispatcher.BeginInvoke(scene.Back)) { Whole = true });
        var edge = new Border { MaxWidth = Widest, HorizontalAlignment = HorizontalAlignment.Left, Child = _page };
        var holder = new ScrollViewer
        {
            Focusable = false,
            Style = OfficeParts.StyleOf("OverlayScroll"),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = edge,
        };

        // A stage no wider than a panel has the page as in the panel: the page has an edge of its own.
        holder.SizeChanged += (_, _) => edge.Padding = new Thickness(holder.ActualWidth < PaneWidths.Default(Pane.Plan) + (2 * OfficeParts.Gutter) ? 0 : OfficeParts.Gutter);
        _split.Stage = holder;
        _root.Children.Add(_split);
        _root.Loaded += (_, _) => Scene.PreviewKeyDown += OnKey;
        _root.Unloaded += (_, _) => Scene.PreviewKeyDown -= OnKey;
    }

    public override FrameworkElement Root => _root;

    public override StageSplit Split => _split;

    public override OfficeLens? Lens => OfficeLens.Plan;

    /// The legend keeps the weights of the Plan, the lens a release is opened through.
    public override IReadOnlyDictionary<DeckId, string>? Weights =>
        DeckWeights.OfPlan(OfficePlan.Board([.. Scene.Stores.Select(store => new PlanOffice(store.Environment.Name, store.Office))], PlanScale.Day, OfficeStore.Today));

    protected internal override OfficeWork? Selected => new(_store, WorkKind.Release, _number);

    public override void Refresh()
    {
        _page.Refresh();
        DrawKeys();
    }

    protected override void DrawKeys() => Keys.Show(Scene.KeysOf(_page));

    protected override void ClearSelection() => Scene.Back();

    /// The page hears its keys; Esc closes its question first, then goes back.
    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Handled || e.OriginalSource is TextBox)
        {
            return;
        }

        if (InputKeys.IsKey(e.Key, Aiko.Core.Series.InputAction.Back) && InputKeys.Held == ModifierKeys.None)
        {
            if (!_page.CloseQuestion())
            {
                Scene.Back();
            }

            e.Handled = true;
            return;
        }

        e.Handled = _page.PressKey(InputKeys.Pressed(e), InputKeys.Held, e.IsRepeat, typing: false);
    }
}
