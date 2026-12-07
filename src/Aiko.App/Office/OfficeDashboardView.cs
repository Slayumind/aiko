using System.Windows;
using System.Windows.Controls;
using Aiko.Core.Series;

namespace Aiko.App;

/// The dashboard of the Office, the section of the title bar (D-549, D-550). For now it is the
/// ground of the screen and its keys line; the picture of what was done and the panel come with
/// the screen of the dashboard.
sealed class OfficeDashboardView : OfficeView
{
    private readonly DockPanel _root = new() { Background = Tokens.Brush("Background"), LastChildFill = true };
    private readonly KeysLine _keys = new();

    public OfficeDashboardView(OfficeScene scene)
        : base(scene)
    {
        DockPanel.SetDock(_keys, Dock.Bottom);
        _root.Children.Add(_keys);
        _root.Children.Add(new Border());
    }

    public override FrameworkElement Root => _root;

    public override void Refresh() =>
        _keys.Show([new KeyAction(KeyPairs.Search, () => Scene.Go(new OfficePlace(OfficePage.Search)))]);
}
