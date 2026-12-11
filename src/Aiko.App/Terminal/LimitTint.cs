using System.Windows.Media;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// The colour of an environment as its limit runs out (D-537, D-608, D-613): the name over the terminal,
/// the frame of the terminal and the names of the folders take their colours from these brushes,
/// and Set fades all of them at once to the colours of a step (LimitSteps). The sessions, their
/// signs and their times keep their own colours. The brushes stay when the list is drawn anew, so
/// a folder drawn in the middle of a fade fades with the rest.
sealed class LimitTint
{
    private readonly (SolidColorBrush Brush, Func<LimitStep, string> Colour)[] _all;
    private LimitStep _step;

    public LimitTint()
    {
        Name = Make(LimitSteps.NameColour);
        Folder = Make(LimitSteps.FolderColour);
        Line = Make(LimitSteps.LineColour);
        _all = [(Name, LimitSteps.NameColour), (Folder, LimitSteps.FolderColour), (Line, LimitSteps.LineColour)];
    }

    /// The name of the session over the terminal.
    public SolidColorBrush Name { get; }

    /// The name of a folder in the list.
    public SolidColorBrush Folder { get; }

    /// The frame of the terminal.
    public SolidColorBrush Line { get; }

    /// Moves the colour to a step over Motion.Hover; with motion off it changes at once.
    public void Set(LimitStep step)
    {
        if (step == _step)
        {
            return;
        }

        _step = step;
        foreach (var (brush, colour) in _all)
        {
            var to = Tokens.Colour(colour(step));
            if (Motion.IsOn)
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, Motion.To(to, Motion.Hover));
            }
            else
            {
                brush.BeginAnimation(SolidColorBrush.ColorProperty, null);
                brush.Color = to;
            }
        }
    }

    private static SolidColorBrush Make(Func<LimitStep, string> colour) => new(Tokens.Colour(colour(LimitStep.Plain)));
}
