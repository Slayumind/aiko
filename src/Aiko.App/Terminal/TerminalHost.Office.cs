using Aiko.Core.Office;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The Office inside the terminal window (D-468): it comes on the place of the list and the
/// terminal, as the settings do, and shows the Office of the chosen environment.
sealed partial class TerminalHost
{
    private OfficeScene? _officeScene;

    public bool OfficeOpen => _officeScene is not null;

    /// Opens the Office of the chosen environment at a place, or moves the open one there. The
    /// settings close: one scene stands on the place of the terminal at a time.
    public void OpenOffice(OfficePlace? place = null)
    {
        CloseSettings();
        if (Environment() is not { OfficeFolder: not null } environment)
        {
            return;
        }

        if (_officeScene is { } open && open.Store.Environment.Name == environment.Name)
        {
            if (place is not null)
            {
                open.Go(place);
            }
        }
        else
        {
            _officeScene?.Leave();
            _officeScene = NewOffice(environment, place ?? _officeScene?.Place);
            _panel.ShowOffice(_officeScene);
        }

        Show();
        _window.Focus();
        _officeScene.Focus();
    }

    /// Back to the same session, as it was.
    public void CloseOffice()
    {
        if (_officeScene is not { } office)
        {
            return;
        }

        office.Leave();
        _officeScene = null;
        _panel.ShowOffice(null);
        Draw();
        _window.Dispatcher.BeginInvoke(FocusOpenTerminal, System.Windows.Threading.DispatcherPriority.Input);
    }

    private void WireOffice()
    {
        _panel.OfficeAsked += () =>
        {
            if (OfficeOpen)
            {
                CloseOffice();
            }
            else
            {
                OpenOffice();
            }
        };

        // Esc goes back a screen in the Office, and from its first screen back to the session.
        _window.KeyDown += (_, e) =>
        {
            if (e.Key != System.Windows.Input.Key.Escape || e.Handled || _officeScene is not { } office)
            {
                return;
            }

            e.Handled = true;
            if (office.CanGoBack)
            {
                office.Back();
            }
            else
            {
                CloseOffice();
            }
        };
    }

    private OfficeScene NewOffice(Aiko.Core.AikoEnvironment environment, OfficePlace? place)
    {
        var scene = new OfficeScene(new OfficeStore(environment, _window.Dispatcher), place);
        scene.CardAsked += number => OfficeCardWindow.Open(scene, number, _window);
        scene.SessionAsked += number => StartForCard(scene.Store, number);
        scene.PlanDayAsked += () =>
        {
            var folder = scene.Store.Folder;
            CloseOffice();
            StartIn(folder, SessionKind.Claude, Aiko.Core.Strings.OfficePlanDayPrompt);
        };
        return scene;
    }

    /// A session for a card starts in the first folder of its deck, or in the Office folder when the
    /// deck has none (D-481).
    private void StartForCard(OfficeStore store, int number)
    {
        if (store.Office.FindCard(number) is not { } card)
        {
            return;
        }

        var folder = store.Office.FindDeck(card.Deck)?.Folders.FirstOrDefault() ?? store.Folder;
        CloseOffice();
        StartIn(folder, SessionKind.Claude);
    }
}
