using System.Windows;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The register of all decks, the first screen of the Office (D-475, D-476). A stub until the screen is built.
sealed class OfficeDecksView : OfficeView
{
    private readonly System.Windows.Controls.Border _root = new() { Padding = new Thickness(24) };

    public OfficeDecksView(OfficeScene scene) : base(scene)
    {
    }

    public override FrameworkElement Root => _root;

    public override void Refresh() => _root.Child = Text("Decks", "TextTitle", "Ink", FontWeights.Medium);
}