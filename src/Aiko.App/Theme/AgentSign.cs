namespace Aiko.App;

/// The sign of an agent beside its limit, where the environment has two (AIKO-716), and in place of
/// its name in the row of a session and in the choice at the plus: our own drawings, not the logos
/// (D-648). An agent with no drawing has no sign and keeps its name.
static class AgentSign
{
    public static GlyphMark? Draw(string agent, string tone) =>
        agent.Length > 0 && Glyph.Has("agent-" + agent) ? Glyph.Draw("agent-" + agent, GlyphSize.Small, tone) : null;

    /// The agent a row of sessions names, by the name the core gives it; null for one it does not know.
    public static Aiko.Core.AgentDescription? Named(string name) =>
        Aiko.Core.AgentCatalog.All.FirstOrDefault(agent => agent.Name == name);
}
