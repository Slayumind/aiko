using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Office;
using Aiko.Core.Series;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The two changes of the deck itself: N types the title of a new card in a field at the top of the
/// backlog (Enter makes the card at the end of the backlog and the field stays for the next one, Esc
/// or leaving an empty field ends it), and E opens the deck panel on this deck: its name, kind, icon
/// and colour, as when it was made.
sealed partial class OfficeDeckView
{
    private bool _adding;
    private string _addText = "";

    /// Ctrl+Shift+T, the key of a new session everywhere: on a deck, a new empty session in the folder
    /// of the deck, for a task the owner says himself (D-565). The window hears the key itself.
    internal void StartSession() => Scene.StartDeckSession(Store, Deck);

    private void Edit()
    {
        if (Store.Office.FindDeck(Deck) is { } deck)
        {
            _layer.Open(new OfficeNewDeckPanel([Store], deck));
        }
    }

    private void StartAdding()
    {
        if (_board is null)
        {
            return;
        }

        _adding = true;
        Draw();
        _scroll.ScrollToTop();
    }

    private void StopAdding()
    {
        _adding = false;
        _addText = "";
        Draw();
    }

    /// Enter makes the card at the end of the backlog, and the field stays for the next one.
    private void AddCard(string title)
    {
        if (title.Trim().Length == 0)
        {
            return;
        }

        _addText = "";
        Scene.Change(Store, office => OfficeCards.Add(office, Deck, title, OfficeStore.Now, OfficeActor.Owner));
    }

    /// The field of the new card's title with its quiet hint, and the room of a row around it.
    private FrameworkElement AddField()
    {
        var field = new TextBox { Text = _addText, MaxLength = 300 };
        Field(field);
        field.Padding = new Thickness(8, 4, 8, 4);
        field.TextChanged += (_, _) => _addText = field.Text;
        field.KeyDown += (_, e) =>
        {
            if (InputKeys.IsKey(e.Key, InputAction.Open))
            {
                e.Handled = true;
                AddCard(field.Text);
            }
            else if (InputKeys.IsKey(e.Key, InputAction.Back))
            {
                e.Handled = true;
                StopAdding();
                Scene.Focus();
            }
        };
        field.LostKeyboardFocus += (_, e) =>
        {
            // The field is drawn anew after a card is made; only a field that is left for good ends.
            if (field.IsVisible && field.Text.Trim().Length == 0 && e.NewFocus is not TextBox)
            {
                field.Dispatcher.BeginInvoke(() =>
                {
                    if (_adding && _addText.Trim().Length == 0 && !field.IsKeyboardFocusWithin)
                    {
                        StopAdding();
                    }
                }, DispatcherPriority.Input);
            }
        };
        var hint = PlanLook.Small(Strings.OfficeNewCard, "QuietText");
        hint.IsHitTestVisible = false;
        hint.VerticalAlignment = VerticalAlignment.Center;
        hint.Margin = new Thickness(field.Padding.Left + 2, 0, 0, 0);
        void ShowHint() => hint.Visibility = field.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        field.TextChanged += (_, _) => ShowHint();
        ShowHint();
        var place = new Grid { Margin = new Thickness(0, 8, 0, 4) };
        place.Children.Add(field);
        place.Children.Add(hint);
        field.Loaded += (_, _) =>
        {
            Keyboard.Focus(field);
            field.CaretIndex = field.Text.Length;

            // The field stands in Later, which a narrow window has past its edge. The focus scrolls to it
            // only after a key, not after a click.
            IntoSight(place, _scroll);
        };
        return place;
    }
}
