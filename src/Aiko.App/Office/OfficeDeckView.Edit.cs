using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Aiko.App;

/// The pencil of the deck screen opens the deck panel on this deck: its name, kind, icon and
/// colour, as when it was made. The panel stands over the columns and goes on a click beside it.
sealed partial class OfficeDeckView
{
    private readonly Grid _frame = new();
    private readonly Grid _over = new() { Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
    private OfficeNewDeckPanel? _panel;

    private void WirePanel()
    {
        _frame.Children.Add(_root);
        _frame.Children.Add(_over);
        _over.MouseDown += (_, e) =>
        {
            if (e.OriginalSource == _over)
            {
                ClosePanel();
            }
        };
    }

    private void OpenPanel()
    {
        if (_panel is not null)
        {
            _panel.FocusName();
            return;
        }

        if (Store.Office.FindDeck(Deck) is not { } deck)
        {
            return;
        }

        _panel = new OfficeNewDeckPanel([Store], deck);
        _panel.Closed += ClosePanel;
        _over.Children.Add(_panel);
        _over.Visibility = Visibility.Visible;
        Motion.Appear(_panel);
        _panel.FocusName();
    }

    private void ClosePanel()
    {
        if (_panel is null)
        {
            return;
        }

        _over.Children.Clear();
        _over.Visibility = Visibility.Collapsed;
        _panel = null;
        Scene.Focus();
    }
}
