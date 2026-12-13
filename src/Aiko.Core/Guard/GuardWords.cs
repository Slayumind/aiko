using System.Globalization;

namespace Aiko.Core.Guard;

/// The words of the strip of a question of the guard (D-594): what cannot be undone, where the
/// command runs, how long it waits and when it expires.
public static class GuardWords
{
    /// «коммиты уйдут на сервер, вернуть можно только новым коммитом».
    public static string Loses(GuardKind kind) => kind switch
    {
        GuardKind.Push => Strings.GuardLosesPush,
        GuardKind.ResetHard => Strings.GuardLosesReset,
        GuardKind.Clean => Strings.GuardLosesClean,
        GuardKind.RemoveTree => Strings.GuardLosesTree,
        GuardKind.Unread => Strings.GuardLosesUnread,
        _ => Strings.GuardLosesOutside,
    };

    /// «Aiko · Aiko/ · ветка main»: the environment, the folder by its last name and the branch, when
    /// the folder is in a repository.
    public static string Where(string environment, string folder, string? branch)
    {
        var name = FolderPaths.Normal(folder);
        name = name[(name.LastIndexOf('/') + 1)..];
        List<string> parts = [environment, name + "/"];
        if (!string.IsNullOrEmpty(branch))
        {
            parts.Add(string.Format(CultureInfo.InvariantCulture, Strings.GuardBranch, branch));
        }

        return string.Join(" · ", parts.Where(part => part.Length > 0 && part != "/"));
    }

    /// «ждёт 4м», by the one count of a wait (DashWaiting.Age).
    public static string Waits(GuardAsk ask, long now) =>
        string.Format(CultureInfo.InvariantCulture, Strings.GuardWaits, Office.DashWaiting.Age(now - ask.AskedAt));

    /// «истечёт через 26м»; at least a minute, so the last minute does not read «<1м».
    public static string Expires(GuardAsk ask, long now) =>
        string.Format(CultureInfo.InvariantCulture, Strings.GuardExpires, Office.DashWaiting.Age(Math.Max(60_000, ask.ExpiresAt - now)));

    /// The branch of a repository from the text of its .git/HEAD: «ref: refs/heads/main» gives
    /// main; a detached head gives the start of its commit.
    public static string? Branch(string? head)
    {
        var text = head?.Trim() ?? "";
        const string prefix = "ref: refs/heads/";
        return text.StartsWith(prefix, StringComparison.Ordinal) ? text[prefix.Length..]
            : text.Length >= 7 && text.All(char.IsAsciiHexDigit) ? text[..7]
            : null;
    }
}
