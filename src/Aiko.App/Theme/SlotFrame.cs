using System.Windows;
using System.Windows.Controls;

namespace Aiko.App;

/// The open contour of a slot (Keyline, "Slot"): the two ends of a frame, each running SlotCorner
/// along the top and the bottom. It says "something goes here"; a filled place has a whole line.
public sealed class SlotFrame : Grid
{
    public static readonly DependencyProperty LineProperty = DependencyProperty.Register(
        nameof(Line), typeof(System.Windows.Media.Brush), typeof(SlotFrame),
        new PropertyMetadata(null, (target, change) => ((SlotFrame)target).Paint(change.NewValue as System.Windows.Media.Brush)));

    public SlotFrame()
    {
        var line = Tokens.Get<double>("RuleLine");
        Children.Add(End(new Thickness(line, line, 0, line), HorizontalAlignment.Left));
        Children.Add(End(new Thickness(0, line, line, line), HorizontalAlignment.Right));
        IsHitTestVisible = false;
    }

    public System.Windows.Media.Brush? Line
    {
        get => (System.Windows.Media.Brush?)GetValue(LineProperty);
        set => SetValue(LineProperty, value);
    }

    private void Paint(System.Windows.Media.Brush? line)
    {
        foreach (PixelBorder end in Children)
        {
            end.BorderBrush = line;
        }
    }

    private static PixelBorder End(Thickness sides, HorizontalAlignment side) => new()
    {
        Width = Tokens.Get<double>("SlotCorner"),
        HorizontalAlignment = side,
        BorderThickness = sides,
    };
}
