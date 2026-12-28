using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Aiko.App;

/// The small parts every code-built surface uses: text in the faces of the tokens, a field, a dot
/// and the buttons, with one hover, press and focus for all of them. They lived in TerminalPanel,
/// and five other files reached into it for them.
internal static class Widgets
{
    internal static void Field(TextBox box)
    {
        box.FontFamily = Tokens.Mono;
        box.FontSize = Tokens.Get<double>("TextBody");
        box.Foreground = Tokens.Brush("Ink");
        box.CaretBrush = Tokens.Brush("Ink");
        box.Background = Tokens.Brush("Background");
        box.BorderBrush = Tokens.Brush("Hairline");
        box.BorderThickness = new Thickness(1);
        box.Padding = new Thickness(8, 6, 8, 6);
        Hover.SetTemplate(box, true);
        box.Template = (ControlTemplate)OfficeParts.Controls["FieldTemplate"];
    }

    internal static TextBlock Text(string text, string size, string tone, FontWeight weight) => new()
    {
        Text = text,
        FontFamily = Tokens.Mono,
        FontSize = Tokens.Get<double>(size),
        FontWeight = weight,
        Foreground = Tokens.Brush(tone),
        VerticalAlignment = VerticalAlignment.Center,
    };

    internal static TextBlock Mono(string text, string tone) => new()
    {
        Text = text,
        FontFamily = Tokens.Mono,
        FontSize = Tokens.Get<double>("TextTiny"),
        Foreground = Tokens.Brush(tone),
        VerticalAlignment = VerticalAlignment.Center,
    };

    /// A hand mark in a button of a row, such as the buttons of a group in the list of sessions.
    internal static Button Icon(UIElement icon) => IconAction(icon, null, null, ActionSize.Row);

    /// A word that is a stop of the keyboard on a page: Space or Enter does what a click does, and the
    /// focus stands around the word. With no click it only stands, as the chosen word of a choice.
    internal static Button TextStop(FrameworkElement text, string name, Action? click)
    {
        var button = new Button { Content = text, Template = Bare(), Cursor = click is null ? Cursors.Arrow : Cursors.Hand, FocusVisualStyle = FocusRing() };
        System.Windows.Automation.AutomationProperties.SetName(button, name);
        if (click is not null)
        {
            var light = Hover.Light();
            Hover.Brighten(text, light);
            button.MouseEnter += (_, _) => Hover.Fade(light, on: true);
            button.MouseLeave += (_, _) => Hover.Fade(light, on: false);
            button.Click += (_, _) => click();
        }

        return button;
    }

    /// A word as a button of a row, as high as the icons and as wide as the word. The space around
    /// the word is part of the button, as around an icon: two words side by side leave no hole.
    internal static Button Word(TextBlock word)
    {
        word.Margin = new Thickness(6, 0, 6, 0);
        return IconAction(word, null, null, ActionSize.Word);
    }

    /// An action of a bar or a row: an icon of the set in the square of its size, in its tone.
    /// Under the mouse the icon takes the hover tone: Ink, or Positive for done and Destructive for
    /// delete (D-479). The tip says what it does. The size of the square chooses the icon (D-536):
    /// a bar takes 16, a row and the title bar 12, so a button inside a line of text is never
    /// bigger than the buttons beside it.
    internal static Button IconAction(string icon, string? tip, Action click, ActionSize size = ActionSize.Bar, string hoverTone = "Ink", string tone = "Muted")
    {
        var ink = new SolidColorBrush(Tone(tone));
        var glyph = size == ActionSize.Bar ? GlyphSize.Medium : GlyphSize.Small;
        var button = IconAction(Glyph.Draw(icon, glyph, ink), tip, click, size, brighten: false);
        FadeOnHover(button, ink, tone, hoverTone);
        return button;
    }

    /// The one hover of a text or an icon colour: it fades from its tone to the hover tone over
    /// Motion.Hover and back, never snaps. The brush must be the element's own, not a token.
    /// "Ink" means brighter: a neutral tone climbs one step, quiet to muted and muted to ink, as
    /// every hover does (D-540). A tone of a state (Destructive, Positive) is taken as it is.
    internal static void FadeOnHover(UIElement target, SolidColorBrush ink, string tone, string hoverTone)
    {
        var lit = hoverTone == "Ink" && Hover.Step(Tone(tone)) is { } step ? step : Tone(hoverTone);
        target.MouseEnter += (_, _) => ink.BeginAnimation(SolidColorBrush.ColorProperty, Motion.To(lit, Motion.Or0(Motion.Hover)));
        target.MouseLeave += (_, _) => ink.BeginAnimation(SolidColorBrush.ColorProperty, Motion.To(Tone(tone), Motion.Or0(Motion.Hover)));
        Hover.WhenBornUnderMouse(target, () =>
        {
            ink.BeginAnimation(SolidColorBrush.ColorProperty, null);
            ink.Color = lit;
        });
    }

    /// A text that takes the hover tone under the mouse with the one fade (FadeOnHover).
    internal static void FadeOnHover(TextBlock text, string tone = "QuietText", string hoverTone = "Ink") =>
        FadeOnHover(text, text, tone, hoverTone);

    /// A text that brightens while the mouse is over another element, its row or its cell.
    internal static void FadeOnHover(UIElement over, TextBlock text, string tone, string hoverTone = "Ink")
    {
        var ink = new SolidColorBrush(Tone(tone));
        text.Foreground = ink;
        FadeOnHover(over, ink, tone, hoverTone);
    }

    /// The sign before a line the person types: the input of a session and the query of the search.
    internal static TextBlock PromptSign(double fontSize)
    {
        var sign = Mono("›", "Muted");
        sign.FontSize = fontSize;
        return sign;
    }

    /// The focus of a row that goes from edge to edge: the same line, inside the row. Around it the
    /// edge of its column would cut the sides.
    public static Style FocusInside { get; } = InsideRing();

    private static Style InsideRing()
    {
        var line = new FrameworkElementFactory(typeof(PixelBorder));
        line.SetValue(Border.BorderBrushProperty, Tokens.Brush("Ink"));
        line.SetValue(Border.BorderThicknessProperty, new Thickness(Tokens.Get<double>("RuleLine")));
        return new Style { Setters = { new Setter(Control.TemplateProperty, new ControlTemplate { VisualTree = line }) } };
    }

    /// The one button that is only a mark (D-332): a square from the tokens, the press and the focus
    /// of every button. Under the mouse the mark grows brighter and nothing lays a ground under it
    /// (D-540): a row it stands in may be lit or chosen itself. brighten: false for a mark that
    /// fades with a brush of its own (FadeOnHover).
    internal static Button IconAction(UIElement mark, string? tip, Action? click, ActionSize size, bool brighten = true)
    {
        var (width, height) = Square(size);
        var face = new Grid { Width = width, Height = height, Background = Brushes.Transparent };

        // In the middle of its square: a line left to stretch draws from the left edge.
        if (mark is FrameworkElement drawn)
        {
            drawn.HorizontalAlignment = HorizontalAlignment.Center;
            drawn.VerticalAlignment = VerticalAlignment.Center;
        }

        face.Children.Add(mark);
        var button = new Button { Content = face, Cursor = Cursors.Hand, Template = Bare(), FocusVisualStyle = FocusRing(), ToolTip = tip };
        if (brighten)
        {
            var light = Hover.Light();
            Hover.Brighten(face, light);
            button.MouseEnter += (_, _) => Hover.Fade(light, on: true);
            button.MouseLeave += (_, _) => Hover.Fade(light, on: false);
        }

        if (click is not null)
        {
            button.Click += (_, _) => click();
        }

        Motion.SetPress(button, true);
        WindowChromeHit(button);
        return button;
    }

    /// The square of an action. A button of the title bar is as high as the bar.
    private static (double Width, double Height) Square(ActionSize size) => size switch
    {
        ActionSize.Row => (Tokens.Get<double>("ActionRow"), Tokens.Get<double>("ActionRow")),
        ActionSize.Word => (double.NaN, Tokens.Get<double>("ActionRow")),
        ActionSize.Title => (Tokens.Get<double>("ActionTitle"), double.NaN),
        _ => (Tokens.Get<double>("ActionBar"), Tokens.Get<double>("ActionBar")),
    };

    private static Color Tone(string tone) => ((SolidColorBrush)Tokens.Brush(tone)).Color;

    /// Shows or hides a part over the hover time, such as the cross of a row that comes with the
    /// mouse. The light of the hover itself is Hover.Fade.
    internal static void Fade(UIElement part, bool on) =>
        part.BeginAnimation(UIElement.OpacityProperty, Motion.To(on ? 1 : 0, Motion.Or0(Motion.Hover), Motion.Standard));

    /// A row or a chip that grows brighter under the mouse (D-540). It returns the light, so a row
    /// that stays lit for another reason can light it too (Hover.Fade). The target gets a clear
    /// background, so the mouse finds it between its words.
    internal static FrameworkElement LightOnHover(Border target)
    {
        target.Background ??= Brushes.Transparent;
        return Hover.On(target);
    }

    internal static ControlTemplate Bare()
    {
        var template = new ControlTemplate(typeof(Button));
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        template.VisualTree = presenter;
        return template;
    }

    /// The focus of the keyboard (Keyline): a line of Ink as thick as RuleLine, FocusGap away from
    /// the thing, on a ring of Background that fills the gap. The ring is FocusRing wide in all, an
    /// even number, so at 150 % it still stands on whole pixels; the ground keeps the line apart
    /// from a mass or a coloured row under it.
    internal static Style FocusRing()
    {
        var reach = Tokens.Get<double>("FocusRing");
        var line = Tokens.Get<double>("RuleLine");
        var ring = new FrameworkElementFactory(typeof(PixelBorder));
        ring.SetValue(Border.BorderBrushProperty, Tokens.Brush("Background"));
        ring.SetValue(Border.BorderThicknessProperty, new Thickness(Tokens.Get<double>("FocusGap")));
        ring.SetValue(FrameworkElement.MarginProperty, new Thickness(-reach + line));
        var outline = new FrameworkElementFactory(typeof(PixelBorder));
        outline.SetValue(Border.BorderBrushProperty, Tokens.Brush("Ink"));
        outline.SetValue(Border.BorderThicknessProperty, new Thickness(line));
        outline.SetValue(FrameworkElement.MarginProperty, new Thickness(-reach));
        var both = new FrameworkElementFactory(typeof(Grid));
        both.AppendChild(ring);
        both.AppendChild(outline);
        return new Style { Setters = { new Setter(Control.TemplateProperty, new ControlTemplate { VisualTree = both }) } };
    }

    /// The title bar belongs to the window for dragging; what can be pressed in it says so.
    internal static void WindowChromeHit(IInputElement element) =>
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(element, true);
}

/// Where an icon action stands. The size of its square comes from the tokens.
internal enum ActionSize
{
    /// The bar of an Office screen or of a document window.
    Bar,

    /// A row of a list or a table, or a field.
    Row,

    /// The title bar of the main window: from its top to its line.
    Title,

    /// A word in a row of icons: as wide as the word.
    Word,
}
