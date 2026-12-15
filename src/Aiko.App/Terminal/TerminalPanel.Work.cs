using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Aiko.Core.Series;

namespace Aiko.App;

/// The card or the release a session works on, in the panel at the right of its terminal (D-590):
/// the same panel as on a screen of the Office (StageSplit), with the same page in it. The terminal
/// gives it the room, as it does to the list of sessions; the edge of the panel drags as theirs
/// does. While the keys are in the panel, the keys line shows the pairs of the page.
sealed partial class TerminalPanel
{
    /// The terminal and its frame on the left, the page of the card or release on the right.
    private StageSplit _workSplit = null!;

    /// The page sits in a holder that takes the keys, so the page hears them away from the terminal.
    private readonly Border _workHolder = new() { Focusable = true, FocusVisualStyle = null, Background = System.Windows.Media.Brushes.Transparent };

    private OfficeDocumentPage? _work;

    /// The area of the terminal in a split with the panel of the work, built once with the window.
    private UIElement WorkSplit(UIElement main)
    {
        // The widths go where the widths of the other panels go; the window gives Panes later.
        _workSplit = new StageSplit(Pane.Work, new PaneMemory(pane => Panes.Saved(pane), (pane, width) => Panes.Save(pane, width)))
        {
            Stage = main,
        };

        // Let go far to the right, the panel goes away as Esc takes it: a page has nothing to fold to.
        _workSplit.Dismissed += CloseWork;
        _workHolder.PreviewKeyDown += WorkKeyDown;
        _workHolder.PreviewMouseDown += (_, _) => TakeWorkKeys();
        _workHolder.IsKeyboardFocusWithinChanged += (_, _) => ShowWorkKeys();
        return _workSplit;
    }

    /// The holder of the page: the host hands it to the page as the place where keys go up.
    public UIElement WorkHolder => _workHolder;

    /// The page in the panel now, or null.
    public OfficeDocumentPage? Work => _work;

    /// The page goes into the panel and takes the keys; null takes the panel away.
    public void ShowWork(OfficeDocumentPage? page)
    {
        if (_work is not null)
        {
            _work.KeysChanged -= ShowWorkKeys;
        }

        _work = page;
        _workHolder.Child = page;
        _workSplit.FadeNext();
        _workSplit.Panel = page is null ? null : _workHolder;
        if (page is null)
        {
            ShowWorkKeys();
            return;
        }

        page.KeysChanged += ShowWorkKeys;
        _workKeys++;
        Dispatcher.BeginInvoke(() => Keyboard.Focus(_workHolder), System.Windows.Threading.DispatcherPriority.Input);
    }

    /// The panel goes, and the keys it had go back to the terminal. Keys that were elsewhere stay
    /// there: the agent can unlink the session while the owner types in another field.
    public void CloseWork()
    {
        if (_work is null)
        {
            return;
        }

        var hadKeys = _workHolder.IsKeyboardFocusWithin;
        ShowWork(null);
        WorkClosed?.Invoke();
        if (hadKeys)
        {
            KeysBackAsked?.Invoke();
        }
    }

    /// The panel of the work went away: by Esc, by its edge, or by the page itself.
    public event Action? WorkClosed;

    /// A press in the panel takes the keys from the terminal, so Esc and the pairs of the page work
    /// again. WPF gives the keys only to a field or a button that was pressed, not to words. A field
    /// of the page that has the caret keeps it.
    private void TakeWorkKeys()
    {
        if (!_workHolder.IsKeyboardFocusWithin)
        {
            Keyboard.Focus(_workHolder);
        }
    }

    /// Esc answers a question of the page first, then closes it: the panel goes away, or the page it was
    /// opened from comes back (D-644); a field of the page
    /// keeps its own keys; every other key goes to the page, as on a screen of the Office.
    private void WorkKeyDown(object sender, KeyEventArgs e)
    {
        if (_work is not { } page || e.Handled || e.OriginalSource is TextBox)
        {
            return;
        }

        if (InputKeys.IsKey(e.Key, InputAction.Back) && Keyboard.Modifiers == ModifierKeys.None)
        {
            if (!page.CloseQuestion())
            {
                page.Close();
            }

            e.Handled = true;
            return;
        }

        e.Handled = page.PressKey(InputKeys.Pressed(e), Keyboard.Modifiers, e.IsRepeat, typing: false);
    }

    /// The keys line has the pairs of the page while the keys are in the panel, and the pairs of
    /// the sessions again when they leave it.
    private void ShowWorkKeys()
    {
        _workKeys++;
        if (_view is { } view)
        {
            ShowKeys(view);
        }
    }

    /// Counts the changes of the pairs of the page, so the keys line draws them again.
    private int _workKeys;

    /// The page whose pairs the keys line shows now: the keys are in the panel.
    private OfficeDocumentPage? WorkInKeys => _work is { } page && _workHolder.IsKeyboardFocusWithin ? page : null;
}
