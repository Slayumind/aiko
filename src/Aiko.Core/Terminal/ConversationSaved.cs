using System.Text.RegularExpressions;

namespace Aiko.Core.Terminal;

/// What the disk shows of one folder: the names in it, or that it cannot be read.
public sealed record FolderLook(IReadOnlyList<string> Names, bool Readable = true)
{
    public static readonly FolderLook Unreadable = new([], false);
}

/// Whether an agent saved a conversation, by the path in its description (AgentDescription.Saved),
/// so that a started session comes back to it and not to an empty one. The disk comes through look:
/// the names of a folder, Unreadable, or null where no folder is.
public static class ConversationSaved
{
    /// An empty path or id is not saved: the folder of the account is never taken for the
    /// conversation. A folder on the way that cannot be read is unsure, and unsure resumes, as a
    /// started session did before.
    public static bool OnDisk(string saved, string account, string id, Func<string, FolderLook?> look)
    {
        if (saved.Length == 0 || id.Length == 0)
        {
            return false;
        }

        IReadOnlyList<string> found = [account];
        foreach (var part in saved.Replace("{conversation}", id, StringComparison.Ordinal).Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var next = new List<string>();
            foreach (var folder in found)
            {
                switch (look(folder))
                {
                    case null:
                        continue;
                    case { Readable: false }:
                        return true;
                    case { } shown:
                        next.AddRange(shown.Names.Where(name => Matches(part, name)).Select(name => folder.TrimEnd('/', '\\') + "/" + name));
                        break;
                }
            }

            found = next;
        }

        return found.Count > 0;
    }

    /// A name against a part of the path: * is any text, ? one character, case aside.
    public static bool Matches(string pattern, string name) =>
        Regex.IsMatch(name, "^" + Regex.Escape(pattern).Replace("\\*", ".*", StringComparison.Ordinal).Replace("\\?", ".", StringComparison.Ordinal) + "$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
}
