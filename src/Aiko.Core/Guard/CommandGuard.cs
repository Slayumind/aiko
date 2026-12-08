using System.Text;

namespace Aiko.Core.Guard;

/// What a command does that cannot be undone (D-594).
public enum GuardKind
{
    /// git push in any form: the commits leave the machine.
    Push,

    /// git reset --hard: changes that were not committed are gone.
    ResetHard,

    /// git clean -f: files git does not track are gone.
    Clean,

    /// A recursive delete anywhere: rm -r, Remove-Item -Recurse, rd /s.
    RemoveTree,

    /// A delete of a path outside the folder of the project.
    RemoveOutside,
}

/// The first part of a command that cannot be undone, and its kind.
public sealed record GuardRisk(GuardKind Kind, string Command);

/// Finds the commands the hook of Aiko stops before they run, in any permission mode (D-594):
/// git push, git reset --hard, git clean -f, a recursive delete and a delete outside the folder of
/// the project. Bash and PowerShell are read by the same rules: a command is cut into parts at
/// ; &amp;&amp; || | and new lines, a part into words with quotes, and a shell inside a shell (bash -c,
/// pwsh -Command) is read again. cd and Set-Location move the folder the next parts run in. A path
/// the guard cannot place, such as one with an unknown variable, counts as outside: in doubt it
/// asks. Rows: spec/cases/command-guard.
public static class CommandGuard
{
    private static readonly HashSet<string> Deletes = new(StringComparer.OrdinalIgnoreCase)
    {
        "rm", "del", "erase", "rmdir", "rd", "remove-item", "ri", "unlink",
    };

    private static readonly HashSet<string> Prefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "sudo", "env", "command", "builtin", "exec", "nohup", "time", "&", ".",
    };

    private static readonly HashSet<string> Shells = new(StringComparer.OrdinalIgnoreCase)
    {
        "bash", "sh", "zsh", "pwsh", "powershell", "cmd", "bash.exe", "sh.exe", "pwsh.exe", "powershell.exe", "cmd.exe",
    };

    /// The first risk of the command, or null when it can be undone. folder is where the session
    /// runs, home and temp are the folders of the user and of temporary files: a delete inside temp
    /// is not asked about.
    public static GuardRisk? Check(string? command, string folder, string home, string temp) =>
        string.IsNullOrWhiteSpace(command) ? null : Check(command, new Places(Normal(folder), Normal(home), Normal(temp)), Normal(folder), depth: 0);

    private sealed record Places(string Folder, string Home, string Temp);

    private static GuardRisk? Check(string command, Places places, string here, int depth)
    {
        foreach (var part in Parts(command))
        {
            var words = Words(part);
            while (words.Count > 0 && (Prefixes.Contains(words[0]) || words[0].Contains('=') && !words[0].StartsWith('-')))
            {
                words.RemoveAt(0);
            }

            if (words.Count == 0)
            {
                continue;
            }

            var name = Name(words[0]);
            if (name is "cd" or "set-location" or "sl" or "chdir" or "pushd")
            {
                here = words.Count > 1 ? Place(words[1], here, places) ?? here : places.Home;
                continue;
            }

            if (Shells.Contains(name) && Inner(words) is { } inner && depth < 3)
            {
                if (Check(inner, places, here, depth + 1) is { } risk)
                {
                    return risk;
                }

                continue;
            }

            if (name == "git" && Git(words) is { } kind)
            {
                return new GuardRisk(kind, part.Trim());
            }

            if (Deletes.Contains(name) && Delete(words, here, places) is { } deleting)
            {
                return new GuardRisk(deleting, part.Trim());
            }
        }

        return null;
    }

    /// The program without its folder and without .exe.
    private static string Name(string word)
    {
        var name = word.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..].ToLowerInvariant();
        return name.EndsWith(".exe", StringComparison.Ordinal) ? name[..^4] : name;
    }

    /// The command a shell is given to run: bash -c "…", pwsh -Command "…", cmd /c "…".
    private static string? Inner(List<string> words)
    {
        for (var at = 1; at < words.Count - 1; at++)
        {
            var flag = words[at].ToLowerInvariant();
            if (flag is "-c" or "/c" or "/k" || flag.Length >= 2 && "-command".StartsWith(flag, StringComparison.Ordinal) && flag != "-")
            {
                return string.Join(' ', words.Skip(at + 1));
            }
        }

        return null;
    }

    private static GuardKind? Git(List<string> words)
    {
        // Options of git itself come before the command: -C path, -c key=value, --git-dir=…
        var at = 1;
        while (at < words.Count && words[at].StartsWith('-'))
        {
            at += words[at] is "-C" or "-c" ? 2 : 1;
        }

        if (at >= words.Count)
        {
            return null;
        }

        var rest = words.Skip(at + 1).ToList();
        return words[at].ToLowerInvariant() switch
        {
            "push" => GuardKind.Push,
            "reset" when rest.Any(w => w == "--hard") => GuardKind.ResetHard,
            "clean" when rest.Any(w => w == "--force" || w.Length > 1 && w[0] == '-' && w[1] != '-' && w.Contains('f')) => GuardKind.Clean,
            _ => null,
        };
    }

    private static GuardKind? Delete(List<string> words, string here, Places places)
    {
        var recursive = false;
        var paths = new List<string>();
        for (var at = 1; at < words.Count; at++)
        {
            var word = words[at];
            if (word == "--")
            {
                paths.AddRange(words.Skip(at + 1));
                break;
            }

            if (IsRecursive(word))
            {
                recursive = true;
            }
            else if (word.StartsWith('-') || word.StartsWith('/') && word.Length == 2)
            {
                // A PowerShell parameter that takes a value: -Path x, -LiteralPath x.
                if (word.Length > 2 && ("-path".StartsWith(word, StringComparison.OrdinalIgnoreCase) || "-literalpath".StartsWith(word, StringComparison.OrdinalIgnoreCase)) && at + 1 < words.Count)
                {
                    paths.Add(words[++at]);
                }
            }
            else
            {
                paths.Add(word);
            }
        }

        if (recursive)
        {
            return GuardKind.RemoveTree;
        }

        return paths.Any(path => Place(path, here, places) is not { } place || !Inside(place, places.Folder) && !Inside(place, places.Temp) || IsRoot(place))
            ? GuardKind.RemoveOutside
            : null;
    }

    /// -r, -R, -rf, -fr in Bash; -Recurse and its short forms in PowerShell; /s in cmd.
    private static bool IsRecursive(string word)
    {
        if (word is "--recursive" or "/s" or "/S")
        {
            return true;
        }

        if (word.Length < 2 || word[0] != '-' || word[1] == '-')
        {
            return false;
        }

        var letters = word[1..];
        if (letters.All(c => "rRfvidI".Contains(c)))
        {
            return letters.Contains('r') || letters.Contains('R');
        }

        return letters.Length >= 3 && "recurse".StartsWith(letters, StringComparison.OrdinalIgnoreCase);
    }

    /// Where a path is, with forward slashes; null when it cannot be told (an unknown variable).
    private static string? Place(string path, string here, Places places)
    {
        var text = path.Trim().Replace('\\', '/');
        foreach (var (name, value) in new[]
        {
            ("~", places.Home), ("$HOME", places.Home), ("${HOME}", places.Home), ("$env:USERPROFILE", places.Home), ("%USERPROFILE%", places.Home),
            ("$TEMP", places.Temp), ("$TMP", places.Temp), ("$TMPDIR", places.Temp), ("$env:TEMP", places.Temp), ("$env:TMP", places.Temp), ("%TEMP%", places.Temp), ("/tmp", places.Temp),
            ("$PWD", here), ("$pwd", here), (".", here),
        })
        {
            if (text.Equals(name, StringComparison.OrdinalIgnoreCase) || text.StartsWith(name + "/", StringComparison.OrdinalIgnoreCase))
            {
                text = value + text[name.Length..];
                break;
            }
        }

        if (text.Contains('$') || text.Contains('%') || text.Length == 0)
        {
            return null;
        }

        // Git Bash writes C:/ as /c/.
        if (text.Length >= 2 && text[0] == '/' && char.IsAsciiLetter(text[1]) && (text.Length == 2 || text[2] == '/'))
        {
            text = char.ToUpperInvariant(text[1]) + ":" + (text.Length > 2 ? text[2..] : "/");
        }

        var absolute = text.StartsWith('/') || text.Length >= 2 && text[1] == ':';
        return Normal(absolute ? text : here + "/" + text);
    }

    /// Forward slashes, no . or .. parts, no slash at the end.
    private static string Normal(string path)
    {
        var text = path.Replace('\\', '/');
        var root = text.StartsWith("//", StringComparison.Ordinal) ? "//" : text.StartsWith('/') ? "/" : "";
        var parts = new List<string>();
        foreach (var part in text.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (part == ".")
            {
                continue;
            }

            if (part == "..")
            {
                if (parts.Count > 1 || parts.Count == 1 && !parts[0].EndsWith(':'))
                {
                    parts.RemoveAt(parts.Count - 1);
                }

                continue;
            }

            parts.Add(part);
        }

        return root + string.Join('/', parts);
    }

    private static bool Inside(string path, string folder) =>
        folder.Length > 0 && (path.Equals(folder, StringComparison.OrdinalIgnoreCase) || path.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase))
        && !path.Equals(folder, StringComparison.OrdinalIgnoreCase);

    private static bool IsRoot(string path) => path is "/" or "//" || path.Length <= 3 && path.Length >= 2 && path[1] == ':';

    /// The parts of a command between ; &amp;&amp; || | &amp; and new lines, outside quotes.
    private static IEnumerable<string> Parts(string command)
    {
        var part = new StringBuilder();
        char? quote = null;
        for (var at = 0; at < command.Length; at++)
        {
            var c = command[at];
            if (quote is { } open)
            {
                part.Append(c);
                if (c == open)
                {
                    quote = null;
                }

                continue;
            }

            if (c is '"' or '\'')
            {
                quote = c;
                part.Append(c);
                continue;
            }

            if (c is ';' or '\n' or '\r' or '|' || c == '&' && at + 1 < command.Length && command[at + 1] == '&')
            {
                yield return part.ToString();
                part.Clear();
                if (at + 1 < command.Length && command[at + 1] == c)
                {
                    at++;
                }

                continue;
            }

            part.Append(c);
        }

        yield return part.ToString();
    }

    /// The words of a part: quotes keep spaces and are taken off.
    private static List<string> Words(string part)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        var any = false;
        char? quote = null;
        foreach (var c in part)
        {
            if (quote is { } open)
            {
                if (c == open)
                {
                    quote = null;
                }
                else
                {
                    word.Append(c);
                }

                continue;
            }

            if (c is '"' or '\'')
            {
                quote = c;
                any = true;
                continue;
            }

            if (char.IsWhiteSpace(c))
            {
                if (word.Length > 0 || any)
                {
                    words.Add(word.ToString());
                    word.Clear();
                    any = false;
                }

                continue;
            }

            word.Append(c);
        }

        if (word.Length > 0 || any)
        {
            words.Add(word.ToString());
        }

        return words;
    }
}
