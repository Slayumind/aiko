using System.Windows;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The roadmap: this month, next month and later (D-474, D-482). A stub until the screen is built.
sealed class OfficeRoadmapView : OfficeView
{
    private readonly System.Windows.Controls.Border _root = new() { Padding = new Thickness(24) };

    public OfficeRoadmapView(OfficeScene scene) : base(scene)
    {
    }

    public override FrameworkElement Root => _root;

    public override void Refresh() => _root.Child = Text("Roadmap", "TextTitle", "Ink", FontWeights.Medium);
}