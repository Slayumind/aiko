namespace Aiko.Core;

/// The agents this version of Aiko can run: every description built into the core.
public static class AgentCatalog
{
    /// The agent of a session or an environment that names none, as every file did before there
    /// could be a second one.
    public const string ClaudeId = "claude";

    private const string Prefix = "agents/";

    public static IReadOnlyList<AgentDescription> All { get; } = Read();

    public static AgentDescription Claude { get; } = All.First(agent => agent.Id == ClaudeId);

    /// Read without regard to case. Null for an agent this version does not know.
    public static AgentDescription? Find(string? id) =>
        All.FirstOrDefault(agent => agent.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    private static List<AgentDescription> Read()
    {
        var assembly = typeof(AgentCatalog).Assembly;
        var names = assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal))
            .Order(StringComparer.Ordinal);

        List<AgentDescription> agents = [];
        foreach (var name in names)
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            agents.Add(AgentDescription.Parse(reader.ReadToEnd())
                ?? throw new InvalidDataException($"{name} is not the description of an agent"));
        }

        return agents;
    }
}
