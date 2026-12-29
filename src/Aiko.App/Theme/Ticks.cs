using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace Aiko.App;

/// The one yes or no of the window (Keyline, «Choice and hover»): «[x] name» or «[ ] name», the style
/// Tick in Controls.xaml. The whole row hears the click, Space turns it from the keyboard, and the
/// name grows one step brighter under the mouse. What stands under the name in a quieter tone and
/// says what the choice does: words, or a part of its own.
///
///     <CheckBox Style="{StaticResource Tick}" Content="{x:Static core:Strings.VoiceToggle}"
///               local:Ticks.What="{x:Static core:Strings.VoiceToggleWhat}" />
public static class Ticks
{
    public static readonly DependencyProperty WhatProperty = DependencyProperty.RegisterAttached(
        "What", typeof(object), typeof(Ticks), new PropertyMetadata(null, OnWhatChanged));

    public static object? GetWhat(DependencyObject element) => element.GetValue(WhatProperty);

    public static void SetWhat(DependencyObject element, object? value) => element.SetValue(WhatProperty, value);

    /// A screen reader says the line after the name and the state.
    private static void OnWhatChanged(DependencyObject tick, DependencyPropertyChangedEventArgs e)
    {
        if (e.NewValue is TextBlock line)
        {
            BindingOperations.SetBinding(tick, AutomationProperties.HelpTextProperty, new Binding(nameof(TextBlock.Text)) { Source = line });
            return;
        }

        AutomationProperties.SetHelpText(tick, e.NewValue as string ?? "");
    }
}
