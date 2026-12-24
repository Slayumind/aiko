namespace Aiko.App;

/// The sign of an agent beside its limit, where the environment has two (AIKO-716), in the second
/// line of a session (D-661) and in the choice at the plus: our own drawings, not the logos (D-648).
/// An agent with no drawing has no sign.
static class AgentSign
{
    public static GlyphMark? Draw(string agent, string tone) =>
        agent.Length > 0 && Glyph.Has("agent-" + agent) ? Glyph.Draw("agent-" + agent, GlyphSize.Small, tone) : null;
}
