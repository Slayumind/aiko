using System.Windows;
using System.Windows.Controls;
using Aiko.Core;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The plus of a folder (D-648). With one agent it starts that agent. With more it opens under the
/// mouse into their names, in words: the agent of the environment stands at the right, where the
/// plus was, and is lit, so a quick click starts it.
sealed class AgentPlus : StackPanel
{
    private readonly StackPanel _names = new() { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
    private readonly Button _plus = Icon(Glyph.Draw("plus", GlyphSize.Small, "Muted"));

    /// agents: the agent of the environment first, then the others.
    public AgentPlus(IReadOnlyList<AgentDescription> agents, Action<string> picked)
    {
        Orientation = Orientation.Horizontal;
        _plus.ToolTip = Strings.TerminalGroupNewSession;
        _plus.Click += (_, _) => picked(agents[0].Id);
        Children.Add(_plus);
        if (agents.Count < 2)
        {
            return;
        }

        foreach (var agent in agents.Reverse())
        {
            _names.Children.Add(NameButton(agent, agent == agents[0], picked));
        }

        Children.Add(_names);
        MouseEnter += (_, _) => Open(true);
        MouseLeave += (_, _) => Open(IsKeyboardFocusWithin);
        _plus.GotKeyboardFocus += (_, _) =>
        {
            // The keyboard goes on to the names, the lit one first.
            Open(true);
            _names.Children[^1].Focus();
        };
        IsKeyboardFocusWithinChanged += (_, _) => Open(IsKeyboardFocusWithin || IsMouseOver);
    }

    /// For the snapshot: as it stands under the mouse.
    internal void Open(bool open)
    {
        if (_names.Children.Count == 0)
        {
            return;
        }

        _names.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        _plus.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
    }

    private static Button NameButton(AgentDescription agent, bool chosen, Action<string> picked)
    {
        var button = Icon(Text(agent.Name, "TextTiny", chosen ? "Ink" : "Muted", FontWeights.Normal));
        ((FrameworkElement)button.Content).Width = double.NaN;
        button.Margin = new Thickness(0, 0, 10, 0);
        button.ToolTip = string.Format(Strings.TerminalNewSessionWith, agent.Name);
        button.Click += (_, _) => picked(agent.Id);
        return button;
    }
}
