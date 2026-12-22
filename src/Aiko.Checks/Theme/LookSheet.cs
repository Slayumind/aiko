using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiko.App;
using Aiko.Core.Series;

namespace Aiko.Checks;

/// --snapshot-look out.png [zoom]: every part of the new look on one sheet, at a window zoom of
/// 100, 115 or 130. It is drawn one to one, so the lines on the picture are the lines of the screen.
static class LookSheet
{
    public static void Write(string path, double zoomPercent)
    {
        var sheet = new StackPanel { Width = 520, Margin = new Thickness(16) };
        sheet.Children.Add(new TitledFrame
        {
            Height = 96,
            Title = Label("Голос в редактор", "Ink"),
            Aside = SignMark.WithWord(StateSign.AsksYou, "ждёт"),
            Content = Label("> добавь голосовой ввод в редактор", "Ink"),
        });
        sheet.Children.Add(Gap());
        foreach (var (value, tone) in new[] { (0.42, "Ink"), (0.78, "LimitNear"), (0.93, "Caution"), (1.0, "Destructive") })
        {
            sheet.Children.Add(new LimitBar { Value = value, Fill = Tokens.Brush(tone), Margin = new Thickness(0, 0, 0, 8) });
        }

        sheet.Children.Add(Gap());
        var marks = new WrapPanel();
        foreach (var sign in Enum.GetValues<StateSign>())
        {
            var mark = SignMark.WithWord(sign, StateSigns.Word(sign));
            mark.Margin = new Thickness(0, 0, 16, 8);
            marks.Children.Add(mark);
        }

        sheet.Children.Add(marks);
        sheet.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Controls.xaml", UriKind.Absolute),
        });
        var style = (Style)sheet.FindResource("Tick");
        sheet.Children.Add(new CheckBox { Style = style, IsChecked = true, Content = "Garden" });
        sheet.Children.Add(new CheckBox { Style = style, Content = "Garden" });

        var zoom = zoomPercent / 100;
        Snapshot.Write(new Border { Child = sheet, LayoutTransform = new ScaleTransform(zoom, zoom) }, path, scale: 1);
    }

    private static TextBlock Label(string text, string tone) => new()
    {
        Text = text,
        FontFamily = Tokens.Mono,
        FontSize = Tokens.Get<double>("TextBody"),
        Foreground = Tokens.Brush(tone),
        Background = Brushes.Transparent,
    };

    private static FrameworkElement Gap() => new Border { Height = 12 };
}
