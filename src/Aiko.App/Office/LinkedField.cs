using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace Aiko.App;

/// A field whose words lead somewhere (D-644). While nobody types in it, the same words with their
/// links stand over it; a click beside a link puts the caret where the mouse is, and the field shows
/// itself again. The field stays in its place all the time, so Tab finds it.
sealed class LinkedField : Grid
{
    private readonly TextBox _field;
    private readonly Border _over = new() { Background = System.Windows.Media.Brushes.Transparent, Cursor = Cursors.IBeam };
    private Func<string, TextBlock>? _words;

    public LinkedField(TextBox field, string placeholder)
    {
        _field = field;
        Children.Add(OfficeFields.Placeholder(field, placeholder));
        Children.Add(_over);
        _over.MouseLeftButtonDown += (_, e) =>
        {
            if (!OnLink(e))
            {
                e.Handled = true;
                _field.CaretIndex = Math.Max(0, _field.GetCharacterIndexFromPoint(e.GetPosition(_field), snapToText: true));
                Keyboard.Focus(_field);
            }
        };
        _field.IsKeyboardFocusedChanged += (_, _) => Draw();
    }

    /// Draws the words over the field; words makes them from the text.
    public void Show(Func<string, TextBlock> words)
    {
        _words = words;
        Draw();
    }

    private void Draw()
    {
        var words = _field.IsKeyboardFocused || _field.Text.Length == 0 ? null : _words?.Invoke(_field.Text);
        _over.Child = words;
        _over.Visibility = words is null ? Visibility.Collapsed : Visibility.Visible;
        _field.Opacity = words is null ? 1 : 0;
    }

    private static bool OnLink(MouseEventArgs e) => e.OriginalSource is Run { Cursor: not null };
}
