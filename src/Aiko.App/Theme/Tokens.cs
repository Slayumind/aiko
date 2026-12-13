using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Aiko.Core;

namespace Aiko.App;

/// The one place that reads the palette. Loaded straight from the dictionary, so a colour is
/// never written down twice.
public static class Tokens
{
    private static readonly ResourceDictionary Dictionary = Load();

    /// Motion asks for its times before there is an Application (--snapshot turns motion off first
    /// thing), and only the class of the Application teaches .NET the address pack://.
    private static ResourceDictionary Load()
    {
        RuntimeHelpers.RunClassConstructor(typeof(Application).TypeHandle);
        return new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/Aiko.App;component/Theme/Tokens.xaml", UriKind.Absolute),
        };
    }

    public static FontFamily Mono => Get<FontFamily>("Mono");

    /// The one shadow of Aiko: only what floats over the window has it.
    public static Effect FloatShadow => Get<Effect>("CardShadow");

    public static Brush Brush(string key) => (Brush)Dictionary[key];

    /// Any token, for controls built in code: they are drawn before they sit in a window, and
    /// FindResource finds nothing there.
    public static T Get<T>(string key) => (T)Dictionary[key];

    public static Color Colour(string key) => (Color)Dictionary[key];

}
