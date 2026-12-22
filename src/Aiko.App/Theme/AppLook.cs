using System.Windows;

namespace Aiko.App;

/// What every window of an application shares, set once when the application is made: the look of
/// tips and the focus of the keyboard. The focus goes in place of the dotted frame of WPF, so a
/// control that sets no focus of its own still draws the one of Keyline (Widgets.FocusRing). A button
/// brings its own frame from the theme of Windows: its style in Controls.xaml names this one.
internal static class AppLook
{
    public static Application Install(Application application)
    {
        Tips.Install(application);
        application.Resources[SystemParameters.FocusVisualStyleKey] = Widgets.FocusRing();
        return application;
    }
}
