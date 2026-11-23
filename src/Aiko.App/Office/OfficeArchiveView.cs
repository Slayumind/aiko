using System.Windows;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The archive of all decks of the environment (D-485, D-487). A stub until the screen is built.
sealed class OfficeArchiveView : OfficeView
{
    private readonly System.Windows.Controls.Border _root = new() { Padding = new Thickness(24) };

    public OfficeArchiveView(OfficeScene scene) : base(scene)
    {
    }

    public override FrameworkElement Root => _root;

    public override void Refresh() => _root.Child = Text("Archive", "TextTitle", "Ink", FontWeights.Medium);
}