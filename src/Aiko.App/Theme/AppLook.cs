using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Aiko.App;

/// What every window of an application shares, set once when the application is made: the look of
/// tips and the focus of the keyboard. The focus goes in place of the dotted frame of WPF, so a
/// control that sets no focus of its own still draws the one of Keyline (Widgets.FocusRing). A button
/// brings its own frame from the theme of Windows: its style in Controls.xaml names this one.
/// Selected text stands on BarTrack, as in the terminal; WPF gives a field the blue of the system. A
/// field of a secret has a default of its own that cannot be changed here: its style says the same.
internal static class AppLook
{
    static AppLook()
    {
        // The selection is drawn under the letters, not as a veil of 40 % over them.
        AppContext.SetSwitch("Switch.System.Windows.Controls.Text.UseAdornerForTextboxSelectionRendering", false);
        TextBoxBase.SelectionBrushProperty.OverrideMetadata(typeof(TextBox), new FrameworkPropertyMetadata(Tokens.Brush("BarTrack")));
        TextBoxBase.SelectionOpacityProperty.OverrideMetadata(typeof(TextBox), new FrameworkPropertyMetadata(1.0));
        TextBoxBase.SelectionTextBrushProperty.OverrideMetadata(typeof(TextBox), new FrameworkPropertyMetadata(Tokens.Brush("Ink")));
    }

    public static Application Install(Application application)
    {
        Tips.Install(application);
        application.Resources[SystemParameters.FocusVisualStyleKey] = Widgets.FocusRing();
        return application;
    }
}
