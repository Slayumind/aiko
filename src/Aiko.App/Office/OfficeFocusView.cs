using System.Windows;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// Focus: Today, Tomorrow and later this week (D-484, D-491, D-492). A stub until the screen is built.
sealed class OfficeFocusView : OfficeView
{
    private readonly System.Windows.Controls.Border _root = new() { Padding = new Thickness(24) };

    public OfficeFocusView(OfficeScene scene) : base(scene)
    {
    }

    public override FrameworkElement Root => _root;

    public override void Refresh() => _root.Child = Text("Focus", "TextTitle", "Ink", FontWeights.Medium);
}