using System.Windows;

namespace Aiko.App;

/// The sign of an agent, at every place that names one in a list or a choice (AIKO-721): beside its
/// limit, in the second line of a session, at the plus, at its account and in the choice of the default
/// provider. Our own drawings, not the logos (D-648). An agent with no drawing has no sign.
static class AgentSign
{
    /// The name of the drawing in the set of icons, for a button that draws it itself.
    public static string? Icon(string agent) =>
        agent.Length > 0 && Glyph.Has("agent-" + agent) ? "agent-" + agent : null;

    public static GlyphMark? Draw(string agent, string tone) =>
        Icon(agent) is { } icon ? Glyph.Draw(icon, GlyphSize.Small, tone) : null;

    /// The sign with its room before the name that follows.
    public static GlyphMark? BeforeName(string agent, string tone)
    {
        var sign = Draw(agent, tone);
        sign?.Margin = new Thickness(0, 0, Tokens.Get<double>("Space6"), 0);
        return sign;
    }
}
