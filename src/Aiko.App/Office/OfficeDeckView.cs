using System.Windows;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// One deck: three columns of statuses, cards grouped by releases and goals (D-477, D-478). A stub
/// until the screen is built.
sealed class OfficeDeckView : OfficeView
{
    private readonly System.Windows.Controls.Border _root = new() { Padding = new Thickness(24) };

    public OfficeDeckView(OfficeScene scene, string deck, int? release)
        : base(scene)
    {
        Deck = deck;
        Release = release;
    }

    public string Deck { get; }

    /// The release whose group is shown first, when the deck was opened from the terminal (D-497).
    public int? Release { get; }

    public override FrameworkElement Root => _root;

    public override void Refresh() => _root.Child = Text(Deck, "TextTitle", "Ink", FontWeights.Medium);
}