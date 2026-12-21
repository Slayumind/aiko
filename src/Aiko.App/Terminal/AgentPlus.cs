using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Aiko.Core;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// The plus of a folder (D-648). With one agent it starts that agent. With more it opens under the
/// mouse into their names, in words: the agent of the environment stands at the right, where the
/// plus was, and is lit, so a quick click starts it. The whole strip of names takes the mouse: a
/// hole between two names would close it on the way from one to the other.
sealed class AgentPlus : StackPanel
{
    private readonly StackPanel _names = new() { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed };
    private readonly Button _plus = Icon(Glyph.Draw("plus", GlyphSize.Small, "Muted"));

    /// The names opened or closed. Covers: they need the place of the buttons beside the plus. With
    /// the keyboard those buttons stay, so it can go back to them.
    public event Action<bool, bool>? Changed;

    /// agents: the agent of the environment first, then the others.
    public AgentPlus(IReadOnlyList<AgentDescription> agents, Action<string> picked)
    {
        Orientation = Orientation.Horizontal;
        Background = Brushes.Transparent;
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
        MouseLeave += (_, _) =>
        {
            // A plus taken out of a list that is drawn anew is not left by the mouse.
            if (PresentationSource.FromVisual(this) is not null)
            {
                Open(IsKeyboardFocusWithin);
            }
        };
        _plus.GotKeyboardFocus += (_, _) =>
        {
            // The keyboard goes on to the names, the lit one first.
            Open(true);
            _names.Children[^1].Focus();
        };
        IsKeyboardFocusWithinChanged += (_, _) => Open(IsKeyboardFocusWithin || IsMouseOver);
    }

    /// The list was drawn anew while the names were open: they stay, if the mouse is still there.
    public void KeepOpen()
    {
        Open(true);
        Dispatcher.BeginInvoke(() => Open(IsMouseOver || IsKeyboardFocusWithin), System.Windows.Threading.DispatcherPriority.Input);
    }

    internal void Open(bool open)
    {
        if (_names.Children.Count == 0)
        {
            return;
        }

        _names.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        _plus.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        Changed?.Invoke(open, open && (IsMouseOver || !IsKeyboardFocusWithin));
    }

    private static Button NameButton(AgentDescription agent, bool chosen, Action<string> picked)
    {
        // The sign of the agent, the chosen one in ink; its name is in the tip.
        var tip = string.Format(Strings.TerminalNewSessionWith, agent.Name);
        if (Glyph.Has("agent-" + agent.Id))
        {
            return Widgets.IconAction("agent-" + agent.Id, tip, () => picked(agent.Id), ActionSize.Row, tone: chosen ? "Ink" : "Muted");
        }

        var button = Word(Text(agent.Name, "TextTiny", chosen ? "Ink" : "Muted", FontWeights.Normal));
        button.ToolTip = tip;
        button.Click += (_, _) => picked(agent.Id);
        return button;
    }
}
