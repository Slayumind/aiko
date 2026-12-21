using System.Text;

namespace Aiko.Core.Guard;

/// What a command does that cannot be undone (D-594).
public enum GuardKind
{
    /// git push in any form: the commits leave the machine.
    Push,

    /// git reset --hard: changes that were not committed are gone.
    ResetHard,

    /// git clean: files git does not track are gone.
    Clean,

    /// A recursive delete anywhere: rm -r, Remove-Item -Recurse, rd /s.
    RemoveTree,

    /// A delete of a path outside the folder of the project.
    RemoveOutside,

    /// A command Aiko cannot read, such as pwsh -EncodedCommand: in doubt it asks.
    Unread,
}

/// The first part of a command that cannot be undone, and its kind.
public sealed record GuardRisk(GuardKind Kind, string Command);

/// Finds the commands the hook of Aiko stops before they run, in any permission mode (D-594):
/// git push, git reset --hard, git clean, a recursive delete and a delete outside the folder of
/// the project. Bash and PowerShell are read by the same rules except for their escapes: a command
/// is cut into parts at ; &amp; | new lines, brackets, braces and backticks, a part into words with
/// quotes, and a shell inside a shell (bash -lc, pwsh -Command) is read again by its own escapes. Shell words (then, do, !) and wrappers
/// with their options (sudo -u x, xargs -0, ForEach-Object) stand before the command and are
/// skipped. git is found anywhere in a part. cd and Set-Location move the folder the next parts run
/// in. In doubt it asks: a path the guard cannot place, a folder after a cd it cannot place, a
/// delete with no path (its paths come from a pipe) and a command it cannot read.
/// Rows: spec/cases/command-guard.
public static class CommandGuard
{
    private static readonly HashSet<string> Deletes = new(StringComparer.OrdinalIgnoreCase)
    {
        "rm", "del", "erase", "rmdir", "rd", "remove-item", "ri", "unlink",
    };

    /// Words that stand before a command: shell words and the call operators of PowerShell.
    private static readonly HashSet<string> Prefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "command", "builtin", "exec", "time", "&", ".", "!", "$",
        "if", "then", "else", "elif", "do", "while", "until", "fi", "done", "try", "finally",
    };

    /// Programs that run the command after their own options, with the options of each that take
    /// the next word as their value: sudo -u x, xargs -I {}, nice -n 10.
    private static readonly Dictionary<string, string[]> Wrappers = new(StringComparer.OrdinalIgnoreCase)
    {
        ["sudo"] = ["-u", "-g", "-C", "-h", "-p", "-U", "-r", "-t", "-D"],
        ["doas"] = ["-u", "-C"],
        ["env"] = ["-u", "-C", "-S"],
        ["nohup"] = [],
        ["nice"] = ["-n"],
        ["timeout"] = ["-s", "-k"],
        ["xargs"] = ["-I", "-n", "-P", "-L", "-s", "-d", "-E", "-a"],
        ["watch"] = ["-n", "-d"],
        ["stdbuf"] = ["-i", "-o", "-e"],
        ["iex"] = [],
        ["invoke-expression"] = [],
        ["foreach-object"] = [],
        ["%"] = [],
        ["call"] = [],
        ["start"] = [],
    };

    private static readonly HashSet<string> Shells = new(StringComparer.OrdinalIgnoreCase)
    {
        "bash", "sh", "zsh", "pwsh", "powershell", "cmd", "bash.exe", "sh.exe", "pwsh.exe", "powershell.exe", "cmd.exe",
    };

    /// The first risk of the command, or null when it can be undone. folder is where the session
    /// runs, home and temp are the folders of the user and of temporary files: a delete inside temp
    /// is not asked about.
    public static GuardRisk? Check(string? command, GuardShell shell, string folder, string home, string temp) =>
        string.IsNullOrWhiteSpace(command) ? null : Check(command, shell, new Places(Normal(folder), Normal(home), Normal(temp)), Normal(folder), depth: 0);

    private sealed record Places(string Folder, string Home, string Temp);

    /// here is the folder the part runs in; null after a cd the guard could not place.
    private static GuardRisk? Check(string command, GuardShell shell, Places places, string? here, int depth)
    {
        if (shell == GuardShell.PowerShell)
        {
            // A backtick at the end of a line goes on with the next line in PowerShell.
            command = command.Replace("`\r\n", " ", StringComparison.Ordinal).Replace("`\n", " ", StringComparison.Ordinal);
        }

        foreach (var (part, words) in Parts(command, shell))
        {
            for (var at = 0; at < words.Count; at++)
            {
                // git anywhere in the part: a word before it may be a wrapper the guard does not know.
                if (Name(words[at]) == "git" && Git(words.Skip(at).ToList()) is { } kind)
                {
                    return new GuardRisk(kind, part.Trim());
                }

                if (Shells.Contains(Name(words[at])) && Inner(words.Skip(at).ToList()) is { } inner)
                {
                    if (inner.Length == 0 || depth >= 3)
                    {
                        return new GuardRisk(GuardKind.Unread, part.Trim());
                    }

                    if (Check(inner, ShellOf(Name(words[at])), places, here, depth + 1) is { } risk)
                    {
                        return risk;
                    }
                }
            }

            SkipToCommand(words);
            if (words.Count == 0)
            {
                continue;
            }

            var name = Name(words[0]);
            if (name is "cd" or "set-location" or "sl" or "chdir" or "pushd")
            {
                // cd - goes back to a folder the guard does not know.
                here = Target(words) is { } target ? target == "-" ? null : Place(target, here, places) : places.Home;
                continue;
            }

            if (Deletes.Contains(name) && Delete(words, here, places) is { } deleting)
            {
                return new GuardRisk(deleting, part.Trim());
            }
        }

        return null;
    }

    /// Takes off what stands before the command: shell words, VAR=value, wrappers and their options.
    private static void SkipToCommand(List<string> words)
    {
        while (words.Count > 0)
        {
            var first = words[0];
            if (Prefixes.Contains(first) || first.Contains('=') && !first.StartsWith('-'))
            {
                words.RemoveAt(0);
                continue;
            }

            if (!Wrappers.TryGetValue(Name(first), out var takesValue))
            {
                return;
            }

            words.RemoveAt(0);
            // An empty word is the title of start: start "" program.
            while (words.Count > 0 && (words[0].Length == 0 || words[0].StartsWith('-') || char.IsAsciiDigit(words[0][0])))
            {
                var option = words[0];
                words.RemoveAt(0);
                if (takesValue.Contains(option, StringComparer.Ordinal) && words.Count > 0)
                {
                    words.RemoveAt(0);
                }
            }
        }
    }

    /// The folder of a cd: its first word that is no option, or the value of -Path; null for none.
    private static string? Target(List<string> words)
    {
        for (var at = 1; at < words.Count; at++)
        {
            var word = words[at];
            if (word.Length > 2 && word.StartsWith('-')
                && ("-path".StartsWith(word, StringComparison.OrdinalIgnoreCase) || "-literalpath".StartsWith(word, StringComparison.OrdinalIgnoreCase)))
            {
                return at + 1 < words.Count ? words[at + 1] : null;
            }

            if (word == "-" || !word.StartsWith('-'))
            {
                return word;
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

    /// The command a shell is given to run: bash -c "…", bash -lc "…", pwsh -Command "…", cmd /c
    /// "…". Empty for a command it cannot read (pwsh -EncodedCommand); null for none.
    private static string? Inner(List<string> words)
    {
        var name = Name(words[0]);
        var power = name is "pwsh" or "powershell";
        for (var at = 1; at < words.Count; at++)
        {
            var flag = words[at];
            var lower = flag.ToLowerInvariant();
            if (power && (lower.Length >= 2 && "-encodedcommand".StartsWith(lower, StringComparison.Ordinal) || lower is "-ec"))
            {
                return "";
            }

            var command = lower is "/c" or "/k"
                || power && lower.Length >= 2 && "-command".StartsWith(lower, StringComparison.Ordinal)
                || !power && name != "cmd" && lower.Length >= 2 && lower[0] == '-' && lower[1] != '-' && lower[1..].All(char.IsAsciiLetter) && lower.Contains('c');
            if (command)
            {
                return at + 1 < words.Count ? string.Join(' ', words.Skip(at + 1)) : null;
            }
        }

        return null;
    }

    private static GuardKind? Git(List<string> words)
    {
        // Options of git itself come before the command. git knows them only by their whole name.
        var at = 1;
        while (at < words.Count && words[at].StartsWith('-'))
        {
            if (IsAlias(words, at))
            {
                return GuardKind.Unread;
            }

            at += GitValues.Contains(words[at]) ? 2 : 1;
        }

        if (at >= words.Count)
        {
            return null;
        }

        var rest = words.Skip(at + 1).ToList();
        switch (words[at].ToLowerInvariant())
        {
            case "push":
                return Options(rest, Push) is { } push && Quiet(push) ? null : GuardKind.Push;
            case "reset":
                return rest.Any(w => w == "--hard") ? GuardKind.ResetHard : null;
            case "clean":
                // Without -f too: the settings of git (clean.requireForce) can let it run.
                return Options(rest, Clean) is { } clean && Quiet(clean) ? null : GuardKind.Clean;
            default:
                return null;
        }
    }

    /// An alias set in the command (-c alias.x=push, --config-env=alias.x=VAR) can stand for any command.
    private static bool IsAlias(List<string> words, int at)
    {
        var value = words[at] switch
        {
            "-c" or "--config-env" when at + 1 < words.Count => words[at + 1],
            var word when word.StartsWith("--config-env=", StringComparison.Ordinal) => word["--config-env=".Length..],
            _ => "",
        };
        return value.StartsWith("alias.", StringComparison.OrdinalIgnoreCase);
    }

    /// The options of git itself that take the next word as their value (git -h, git help git).
    private static readonly string[] GitValues = ["-C", "-c", "--git-dir", "--work-tree", "--namespace", "--config-env", "--attr-source"];

    /// The long options of a command of git, with their no- forms, and the options that take a value.
    private sealed record GitOptions(string[] Long, string[] TakesValue);

    /// git push -h, git 2.49.
    private static readonly GitOptions Push = new(
        [
            "--verbose", "--no-verbose", "--quiet", "--no-quiet", "--repo", "--no-repo", "--all", "--no-all",
            "--branches", "--no-branches", "--mirror", "--no-mirror", "--delete", "--no-delete", "--tags", "--no-tags",
            "--dry-run", "--no-dry-run", "--porcelain", "--no-porcelain", "--force", "--no-force",
            "--force-with-lease", "--no-force-with-lease", "--force-if-includes", "--no-force-if-includes",
            "--recurse-submodules", "--no-recurse-submodules", "--thin", "--no-thin", "--receive-pack",
            "--no-receive-pack", "--exec", "--no-exec", "--set-upstream", "--no-set-upstream", "--progress",
            "--no-progress", "--prune", "--no-prune", "--verify", "--no-verify", "--follow-tags", "--no-follow-tags",
            "--signed", "--no-signed", "--atomic", "--no-atomic", "--push-option", "--no-push-option", "--ipv4", "--ipv6",
        ],
        ["o", "--push-option", "--repo", "--receive-pack", "--exec", "--recurse-submodules"]);

    /// git clean -h, git 2.49.
    private static readonly GitOptions Clean = new(
        ["--quiet", "--no-quiet", "--dry-run", "--no-dry-run", "--force", "--no-force", "--interactive", "--no-interactive", "--exclude"],
        ["e", "--exclude"]);

    /// The help changes nothing. A rehearsal changes nothing either: the last of -n, --dry-run and
    /// --no-dry-run decides, as in git.
    private static bool Quiet(List<string> options) =>
        options.Any(o => o is "h" or "--help" or "--help-all")
        || options.LastOrDefault(o => o is "n" or "--dry-run" or "--no-dry-run") is "n" or "--dry-run";

    /// The options in the words after a command of git, in order: a long one by its whole name, a short
    /// one by its letter. A long one may be written as the start of its name, as git reads it; a name
    /// that fits two options or none gives null, and the command is stopped. A bundle such as -fdn is
    /// read left to right. An option that takes a value takes the rest of its word, or the next word, so
    /// a letter or a word there is part of the value and no option. The word -- or --end-of-options
    /// ends the options.
    private static List<string>? Options(List<string> words, GitOptions command)
    {
        var options = new List<string>();
        for (var at = 0; at < words.Count; at++)
        {
            var word = words[at];

            // The options end here: the words after it are paths and refspecs.
            if (word is "--" or "--end-of-options")
            {
                break;
            }

            if (word.StartsWith("--", StringComparison.Ordinal))
            {
                var given = word.Split('=')[0];
                var name = given is "--help" or "--help-all" ? given : LongName(given, command.Long);
                if (name is null)
                {
                    return null;
                }

                options.Add(name);
                at += command.TakesValue.Contains(name) && !word.Contains('=') ? 1 : 0;
            }
            else if (word.Length > 1 && word[0] == '-')
            {
                for (var letter = 1; letter < word.Length; letter++)
                {
                    var option = word[letter].ToString();
                    options.Add(option);
                    if (command.TakesValue.Contains(option))
                    {
                        at += letter == word.Length - 1 ? 1 : 0;
                        break;
                    }
                }
            }
        }

        return options;
    }

    /// The long option a name stands for: the whole name, or the one option whose name starts so.
    private static string? LongName(string given, string[] names)
    {
        if (names.Contains(given))
        {
            return given;
        }

        var fits = names.Where(n => n.StartsWith(given, StringComparison.Ordinal)).Take(2).ToList();
        return fits.Count == 1 ? fits[0] : null;
    }

    private static GuardKind? Delete(List<string> words, string? here, Places places)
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

        // No path: the paths come from a pipe, and the guard cannot tell where they are.
        return paths.Count == 0 || paths.Any(path => Place(path, here, places) is not { } place || !Inside(place, places.Folder) && !Inside(place, places.Temp) || IsRoot(place))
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
    private static string? Place(string path, string? here, Places places)
    {
        var text = path.Trim().Replace('\\', '/');
        foreach (var (name, value) in new[]
        {
            ("~", places.Home), ("$HOME", places.Home), ("${HOME}", places.Home), ("$env:USERPROFILE", places.Home), ("%USERPROFILE%", places.Home),
            ("$TEMP", places.Temp), ("$TMP", places.Temp), ("$TMPDIR", places.Temp), ("$env:TEMP", places.Temp), ("$env:TMP", places.Temp), ("%TEMP%", places.Temp), ("/tmp", places.Temp),
        })
        {
            if (FolderPaths.Contains(name, text))
            {
                text = value + text[name.Length..];
                break;
            }
        }

        foreach (var name in new[] { "$PWD", ".", })
        {
            if (FolderPaths.Contains(name, text))
            {
                if (here is null)
                {
                    return null;
                }

                text = here + text[name.Length..];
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
        return absolute ? Normal(text) : here is null ? null : Normal(here + "/" + text);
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

    private static bool Inside(string path, string folder) => FolderPaths.Below(folder, path);
    private static bool IsRoot(string path) => path is "/" or "//" || path.Length <= 3 && path.Length >= 2 && path[1] == ':';

    /// The parts of a command between ; &amp; | new lines ( ) { } and backticks outside quotes, each
    /// with its text and its words. Quotes keep spaces and are taken off. The escapes are those of the
    /// shell: in Bash a backslash keeps the next character (in double quotes only " \ $ and `), in
    /// PowerShell a backtick does, and "" or '' inside quotes of the same kind is one quote; cmd has
    /// none of them. A character kept by an escape never cuts a part or opens a quote: the word Del
    /// in grep -E "== \"(Esc|Del)\"" is no command.
    private static IEnumerable<(string Text, List<string> Words)> Parts(string command, GuardShell shell)
    {
        var text = new StringBuilder();
        var words = new List<string>();
        var word = new StringBuilder();
        var any = false;
        char? quote = null;

        void EndWord()
        {
            if (word.Length > 0 || any)
            {
                words.Add(word.ToString());
                word.Clear();
                any = false;
            }
        }

        for (var at = 0; at < command.Length; at++)
        {
            var c = command[at];
            var next = at + 1 < command.Length ? command[at + 1] : (char?)null;
            if (Escapes(shell, c, quote, next))
            {
                text.Append(c).Append(next!.Value);
                word.Append(next.Value);
                at++;
                continue;
            }

            if (quote is { } open)
            {
                text.Append(c);
                if (c == open && shell == GuardShell.PowerShell && next == open)
                {
                    // "" inside "…" and '' inside '…' are one quote in PowerShell.
                    text.Append(c);
                    word.Append(c);
                    at++;
                }
                else if (c == open)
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
                text.Append(c);
                continue;
            }

            if (c is ';' or '\n' or '\r' or '|' or '&' or '(' or ')' or '{' or '}' or '`')
            {
                EndWord();
                yield return (text.ToString(), words);
                text.Clear();
                words = [];
                if (next == c)
                {
                    at++;
                }

                continue;
            }

            text.Append(c);
            if (char.IsWhiteSpace(c))
            {
                EndWord();
            }
            else
            {
                word.Append(c);
            }
        }

        EndWord();
        yield return (text.ToString(), words);
    }

    /// Whether c keeps the next character as it is, by the rules of the shell.
    private static bool Escapes(GuardShell shell, char c, char? quote, char? next) => next is { } kept && shell switch
    {
        GuardShell.Bash => c == '\\' && quote != '\'' && (quote is null ? kept is not ('\n' or '\r') : kept is '"' or '\\' or '$' or '`'),
        GuardShell.PowerShell => c == '`' && quote != '\'' && kept is not ('\n' or '\r'),
        _ => false,
    };

    /// The shell a program runs its command in; null for a program that is no shell.
    private static GuardShell ShellOf(string name) => name switch
    {
        "pwsh" or "powershell" => GuardShell.PowerShell,
        "cmd" => GuardShell.Cmd,
        _ => GuardShell.Bash,
    };
}

/// The shell a command is written for: its quotes and escapes differ.
public enum GuardShell
{
    /// Bash, sh and zsh; also Git Bash on Windows, the shell of the tool Bash.
    Bash,

    /// PowerShell, the shell of the tool PowerShell.
    PowerShell,

    /// cmd.exe: quotes, no escapes.
    Cmd,
}
