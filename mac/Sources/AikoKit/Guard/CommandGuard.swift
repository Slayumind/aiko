import Foundation

/// What a command does that cannot be undone (D-594). The raw value is the word in the files the
/// hook and the window share, as on Windows.
public enum GuardKind: String, Sendable, Equatable, CaseIterable {
    /// git push in any form: the commits leave the machine.
    case push = "Push"

    /// git reset --hard: changes that were not committed are gone.
    case resetHard = "ResetHard"

    /// git clean: files git does not track are gone.
    case clean = "Clean"

    /// A recursive delete anywhere: rm -r, Remove-Item -Recurse, rd /s.
    case removeTree = "RemoveTree"

    /// A delete of a path outside the folder of the project.
    case removeOutside = "RemoveOutside"

    /// A command Aiko cannot read, such as pwsh -EncodedCommand: in doubt it asks.
    case unread = "Unread"
}

/// The first part of a command that cannot be undone, and its kind.
public struct GuardRisk: Sendable, Equatable {
    public let kind: GuardKind
    public let command: String

    public init(_ kind: GuardKind, _ command: String) {
        self.kind = kind
        self.command = command
    }
}

/// The shell a command is written for: its quotes and escapes differ.
public enum GuardShell: Sendable, Equatable {
    /// Bash, sh and zsh.
    case bash

    /// PowerShell, the shell of the tool PowerShell.
    case powerShell

    /// cmd.exe: quotes, no escapes.
    case cmd
}

/// Finds the commands the hook of Aiko stops before they run, in any permission mode (D-594):
/// git push, git reset --hard, git clean, a recursive delete and a delete outside the folder of
/// the project. The twin of CommandGuard.cs, where the rules are described; the rows of both are in
/// spec/cases/command-guard. In doubt it asks: a path the guard cannot place, a folder after a cd it
/// cannot place, a delete with no path and a command it cannot read.
public enum CommandGuard {
    private static let deletes: Set<String> = ["rm", "del", "erase", "rmdir", "rd", "remove-item", "ri", "unlink"]

    /// Words that stand before a command: shell words and the call operators of PowerShell.
    private static let prefixes: Set<String> = [
        "command", "builtin", "exec", "time", "&", ".", "!", "$",
        "if", "then", "else", "elif", "do", "while", "until", "fi", "done", "try", "finally",
    ]

    /// Programs that run the command after their own options, with the options of each that take
    /// the next word as their value: sudo -u x, xargs -I {}, nice -n 10.
    private static let wrappers: [String: [String]] = [
        "sudo": ["-u", "-g", "-C", "-h", "-p", "-U", "-r", "-t", "-D"],
        "doas": ["-u", "-C"],
        "env": ["-u", "-C", "-S"],
        "nohup": [],
        "nice": ["-n"],
        "timeout": ["-s", "-k"],
        "xargs": ["-I", "-n", "-P", "-L", "-s", "-d", "-E", "-a"],
        "watch": ["-n", "-d"],
        "stdbuf": ["-i", "-o", "-e"],
        "iex": [],
        "invoke-expression": [],
        "foreach-object": [],
        "%": [],
        "call": [],
        "start": [],
    ]

    private static let shells: Set<String> = ["bash", "sh", "zsh", "pwsh", "powershell", "cmd"]

    private struct Places {
        let folder: String
        let home: String
        let temp: String
    }

    /// The first risk of the command, or nil when it can be undone. folder is where the session
    /// runs, home and temp are the folders of the user and of temporary files: a delete inside temp
    /// is not asked about.
    public static func check(_ command: String?, _ shell: GuardShell, folder: String, home: String, temp: String) -> GuardRisk? {
        guard let command, !command.isBlankText else { return nil }
        let places = Places(folder: normal(folder), home: normal(home), temp: normal(temp))
        return check(command, shell, places, here: places.folder, depth: 0)
    }

    /// here is the folder the part runs in; nil after a cd the guard could not place.
    private static func check(_ text: String, _ shell: GuardShell, _ places: Places, here start: String?, depth: Int) -> GuardRisk? {
        var command = text
        var here = start
        if shell == .powerShell {
            // A backtick at the end of a line goes on with the next line in PowerShell.
            command = command.replacingOccurrences(of: "`\r\n", with: " ").replacingOccurrences(of: "`\n", with: " ")
        }

        for part in parts(command, shell) {
            var words = part.words
            for at in words.indices {
                // git anywhere in the part: a word before it may be a wrapper the guard does not know.
                let rest = Array(words[at...])
                let program = name(words[at])
                if program == "git", let kind = git(rest) {
                    return GuardRisk(kind, part.text.trimmedText)
                }

                if shells.contains(program), let inner = inner(rest) {
                    if inner.isEmpty || depth >= 3 {
                        return GuardRisk(.unread, part.text.trimmedText)
                    }

                    if let risk = check(inner, shellOf(program), places, here: here, depth: depth + 1) {
                        return risk
                    }
                }
            }

            skipToCommand(&words)
            guard let first = words.first else { continue }

            let program = name(first)
            if ["cd", "set-location", "sl", "chdir", "pushd"].contains(program) {
                // cd - goes back to a folder the guard does not know.
                if let target = target(words) {
                    here = target == "-" ? nil : place(target, here, places)
                } else {
                    here = places.home
                }
                continue
            }

            if deletes.contains(program), let kind = delete(words, here, places) {
                return GuardRisk(kind, part.text.trimmedText)
            }
        }

        return nil
    }

    /// Takes off what stands before the command: shell words, VAR=value, wrappers and their options.
    private static func skipToCommand(_ words: inout [String]) {
        while let first = words.first {
            if prefixes.contains(first.lowercased()) || (first.contains("=") && !first.hasPrefix("-")) {
                words.removeFirst()
                continue
            }

            guard let takesValue = wrappers[name(first)] else { return }
            words.removeFirst()
            // An empty word is the title of start: start "" program.
            while let option = words.first, option.unicodeScalars.first.map({ $0 == "-" || isDigit($0) }) ?? true {
                words.removeFirst()
                if takesValue.contains(option), !words.isEmpty {
                    words.removeFirst()
                }
            }
        }
    }

    /// The folder of a cd: its first word that is no option, or the value of -Path; nil for none.
    private static func target(_ words: [String]) -> String? {
        for at in words.indices.dropFirst() {
            if isPathOption(words[at]) {
                return at + 1 < words.count ? words[at + 1] : nil
            }

            if words[at] == "-" || !words[at].hasPrefix("-") {
                return words[at]
            }
        }

        return nil
    }

    /// -Path and -LiteralPath of PowerShell and their short forms.
    private static func isPathOption(_ word: String) -> Bool {
        let option = word.lowercased()
        return option.count > 2 && option.hasPrefix("-") && ("-path".hasPrefix(option) || "-literalpath".hasPrefix(option))
    }

    /// The program without its folder and without .exe.
    private static func name(_ word: String) -> String {
        let path = word.replacingOccurrences(of: "\\", with: "/")
        let last = String(path.split(separator: "/", omittingEmptySubsequences: false).last ?? "").lowercased()
        return last.hasSuffix(".exe") ? String(last.dropLast(4)) : last
    }

    /// The command a shell is given to run: bash -c "…", bash -lc "…", pwsh -Command "…", cmd /c
    /// "…". Empty for a command it cannot read (pwsh -EncodedCommand); nil for none.
    private static func inner(_ words: [String]) -> String? {
        let program = name(words[0])
        let power = program == "pwsh" || program == "powershell"
        for at in words.indices.dropFirst() {
            let flag = words[at].lowercased()
            if power, (flag.count >= 2 && "-encodedcommand".hasPrefix(flag)) || flag == "-ec" {
                return ""
            }

            if takesCommand(flag, power: power, cmd: program == "cmd") {
                return at + 1 < words.count ? words[(at + 1)...].joined(separator: " ") : nil
            }
        }

        return nil
    }

    /// Whether the words after this flag of a shell are the command it runs.
    private static func takesCommand(_ flag: String, power: Bool, cmd: Bool) -> Bool {
        if flag == "/c" || flag == "/k" {
            return true
        }

        guard flag.count >= 2, !cmd else { return false }
        if power {
            return "-command".hasPrefix(flag)
        }

        let letters = flag.dropFirst()
        return flag.hasPrefix("-") && letters.unicodeScalars.allSatisfy(isLetter) && letters.contains("c")
    }

    private static func git(_ words: [String]) -> GuardKind? {
        // Options of git itself come before the command. git knows them only by their whole name.
        var at = 1
        while at < words.count, words[at].hasPrefix("-") {
            if isAlias(words, at) { return .unread }
            at += gitValues.contains(words[at]) ? 2 : 1
        }

        guard at < words.count else { return nil }
        let rest = Array(words[(at + 1)...])
        switch words[at].lowercased() {
        case "push":
            guard let push = options(rest, pushOptions) else { return .push }
            return isQuiet(push) ? nil : .push
        case "reset": return rest.contains("--hard") ? .resetHard : nil
        case "clean":
            // Without -f too: the settings of git (clean.requireForce) can let it run.
            guard let clean = options(rest, cleanOptions) else { return .clean }
            return isQuiet(clean) ? nil : .clean
        default: return nil
        }
    }

    /// An alias set in the command (-c alias.x=push, --config-env=alias.x=VAR) can stand for any command.
    private static func isAlias(_ words: [String], _ at: Int) -> Bool {
        let word = words[at]
        var value = ""
        if word == "-c" || word == "--config-env", at + 1 < words.count {
            value = words[at + 1]
        } else if word.hasPrefix("--config-env=") {
            value = String(word.dropFirst("--config-env=".count))
        }
        return value.lowercased().hasPrefix("alias.")
    }

    /// The options of git itself that take the next word as their value (git -h, git help git).
    private static let gitValues: Set<String> = ["-C", "-c", "--git-dir", "--work-tree", "--namespace", "--config-env", "--attr-source"]

    /// The long options of a command of git, with their no- forms, and the options that take a value.
    private struct GitOptions {
        let long: [String]
        let takesValue: Set<String>
    }

    /// git push -h, git 2.49.
    private static let pushOptions = GitOptions(
        long: [
            "--verbose", "--no-verbose", "--quiet", "--no-quiet", "--repo", "--no-repo", "--all", "--no-all",
            "--branches", "--no-branches", "--mirror", "--no-mirror", "--delete", "--no-delete", "--tags", "--no-tags",
            "--dry-run", "--no-dry-run", "--porcelain", "--no-porcelain", "--force", "--no-force",
            "--force-with-lease", "--no-force-with-lease", "--force-if-includes", "--no-force-if-includes",
            "--recurse-submodules", "--no-recurse-submodules", "--thin", "--no-thin", "--receive-pack",
            "--no-receive-pack", "--exec", "--no-exec", "--set-upstream", "--no-set-upstream", "--progress",
            "--no-progress", "--prune", "--no-prune", "--verify", "--no-verify", "--follow-tags", "--no-follow-tags",
            "--signed", "--no-signed", "--atomic", "--no-atomic", "--push-option", "--no-push-option", "--ipv4", "--ipv6",
        ],
        takesValue: ["o", "--push-option", "--repo", "--receive-pack", "--exec", "--recurse-submodules"])

    /// git clean -h, git 2.49.
    private static let cleanOptions = GitOptions(
        long: ["--quiet", "--no-quiet", "--dry-run", "--no-dry-run", "--force", "--no-force", "--interactive", "--no-interactive", "--exclude"],
        takesValue: ["e", "--exclude"])

    /// The help changes nothing. A rehearsal changes nothing either: the last of -n, --dry-run and
    /// --no-dry-run decides, as in git.
    private static func isQuiet(_ options: [String]) -> Bool {
        if options.contains(where: { $0 == "h" || $0 == "--help" || $0 == "--help-all" }) { return true }
        let last = options.last(where: { $0 == "n" || $0 == "--dry-run" || $0 == "--no-dry-run" })
        return last == "n" || last == "--dry-run"
    }

    /// The options in the words after a command of git, in order: a long one by its whole name, a short
    /// one by its letter. A long one may be written as the start of its name, as git reads it; a name
    /// that fits two options or none gives nil, and the command is stopped. A bundle such as -fdn is
    /// read left to right. An option that takes a value takes the rest of its word, or the next word, so
    /// a letter or a word there is part of the value and no option. The word -- or --end-of-options
    /// ends the options.
    private static func options(_ words: [String], _ command: GitOptions) -> [String]? {
        var options: [String] = []
        var at = 0
        while at < words.count {
            let word = words[at]
            // The options end here: the words after it are paths and refspecs.
            if word == "--" || word == "--end-of-options" { break }
            if word.hasPrefix("--") {
                let given = String(word.split(separator: "=", maxSplits: 1, omittingEmptySubsequences: false).first ?? "")
                let found = given == "--help" || given == "--help-all" ? given : longName(given, command.long)
                guard let name = found else { return nil }
                options.append(name)
                if command.takesValue.contains(name), !word.contains("=") { at += 1 }
            } else if word.count > 1, word.hasPrefix("-") {
                let letters = Array(word.dropFirst())
                for (index, letter) in letters.enumerated() {
                    let option = String(letter)
                    options.append(option)
                    if command.takesValue.contains(option) {
                        if index == letters.count - 1 { at += 1 }
                        break
                    }
                }
            }
            at += 1
        }
        return options
    }

    /// The long option a name stands for: the whole name, or the one option whose name starts so.
    private static func longName(_ given: String, _ names: [String]) -> String? {
        if names.contains(given) { return given }
        let fits = names.filter { $0.hasPrefix(given) }
        return fits.count == 1 ? fits[0] : nil
    }

    private static func delete(_ words: [String], _ here: String?, _ places: Places) -> GuardKind? {
        var recursive = false
        var paths: [String] = []
        var at = 1
        while at < words.count {
            let word = words[at]
            if word == "--" {
                paths += words[(at + 1)...]
                break
            }

            if isRecursive(word) {
                recursive = true
            } else if word.hasPrefix("-") || (word.hasPrefix("/") && word.count == 2) {
                // A PowerShell parameter that takes a value: -Path x, -LiteralPath x.
                if isPathOption(word), at + 1 < words.count {
                    at += 1
                    paths.append(words[at])
                }
            } else {
                paths.append(word)
            }
            at += 1
        }

        if recursive {
            return .removeTree
        }

        // No path: the paths come from a pipe, and the guard cannot tell where they are.
        let known = !paths.isEmpty && paths.allSatisfy { path in
            guard let place = place(path, here, places), !isRoot(place) else { return false }
            return FolderPaths.below(places.folder, place) || FolderPaths.below(places.temp, place)
        }
        return known ? nil : .removeOutside
    }

    /// -r, -R, -rf, -fr in Bash; -Recurse and its short forms in PowerShell; /s in cmd.
    private static func isRecursive(_ word: String) -> Bool {
        if word == "--recursive" || word == "/s" || word == "/S" {
            return true
        }

        guard word.count >= 2, word.hasPrefix("-"), !word.hasPrefix("--") else { return false }
        let letters = String(word.dropFirst())
        if letters.allSatisfy({ "rRfvidI".contains($0) }) {
            return letters.contains("r") || letters.contains("R")
        }

        return letters.count >= 3 && "recurse".hasPrefix(letters.lowercased())
    }

    /// Where a path is, with forward slashes; nil when it cannot be told (an unknown variable).
    private static func place(_ path: String, _ here: String?, _ places: Places) -> String? {
        var text = path.trimmedText.replacingOccurrences(of: "\\", with: "/")
        let named = [
            ("~", places.home), ("$HOME", places.home), ("${HOME}", places.home),
            ("$env:USERPROFILE", places.home), ("%USERPROFILE%", places.home),
            ("$TEMP", places.temp), ("$TMP", places.temp), ("$TMPDIR", places.temp),
            ("$env:TEMP", places.temp), ("$env:TMP", places.temp), ("%TEMP%", places.temp), ("/tmp", places.temp),
        ]
        if let (name, value) = named.first(where: { FolderPaths.contains($0.0, text) }) {
            text = value + String(text.dropFirst(name.count))
        }

        if let name = ["$PWD", "."].first(where: { FolderPaths.contains($0, text) }) {
            guard let here else { return nil }
            text = here + String(text.dropFirst(name.count))
        }

        if text.isEmpty || text.contains("$") || text.contains("%") {
            return nil
        }

        // Git Bash writes C:/ as /c/.
        let scalars = Array(text.unicodeScalars)
        if scalars.count >= 2, scalars[0] == "/", isLetter(scalars[1]), scalars.count == 2 || scalars[2] == "/" {
            text = String(scalars[1]).uppercased() + ":" + (scalars.count > 2 ? String(text.dropFirst(2)) : "/")
        }

        let absolute = text.hasPrefix("/") || text.dropFirst().first == ":"
        return absolute ? normal(text) : here.map { normal($0 + "/" + text) }
    }

    /// Forward slashes, no . or .. parts, no slash at the end.
    private static func normal(_ path: String) -> String {
        let text = path.replacingOccurrences(of: "\\", with: "/")
        let root = text.hasPrefix("//") ? "//" : text.hasPrefix("/") ? "/" : ""
        var parts: [String] = []
        for part in text.unicodeScalars.split(separator: "/").map({ String($0) }) where part != "." {
            if part != ".." {
                parts.append(part)
            } else if parts.count > 1 || (parts.count == 1 && !parts[0].hasSuffix(":")) {
                parts.removeLast()
            }
        }

        return root + parts.joined(separator: "/")
    }

    private static func isRoot(_ path: String) -> Bool {
        path == "/" || path == "//" || (path.count <= 3 && path.dropFirst().first == ":")
    }

    private static func isLetter(_ scalar: Unicode.Scalar) -> Bool {
        ("a"..."z").contains(scalar) || ("A"..."Z").contains(scalar)
    }

    private static func isDigit(_ scalar: Unicode.Scalar) -> Bool { ("0"..."9").contains(scalar) }

    /// The parts of a command between ; & | new lines ( ) { } and backticks outside quotes, each
    /// with its text and its words. Quotes keep spaces and are taken off. The escapes are those of
    /// the shell: in Bash a backslash keeps the next character (in double quotes only " \ $ and `),
    /// in PowerShell a backtick does, and "" or '' inside quotes of the same kind is one quote; cmd
    /// has none of them. A character kept by an escape never cuts a part or opens a quote.
    ///
    /// Read by scalars: to Swift "\r\n" is one Character, and a new line hidden in it would join
    /// two commands into one.
    private static func parts(_ command: String, _ shell: GuardShell) -> [(text: String, words: [String])] {
        let all = Array(command.unicodeScalars)
        var found: [(text: String, words: [String])] = []
        var text = String.UnicodeScalarView()
        var words: [String] = []
        var word = String.UnicodeScalarView()
        var any = false
        var quote: Unicode.Scalar?

        func endWord() {
            if !word.isEmpty || any {
                words.append(String(word))
                word = String.UnicodeScalarView()
                any = false
            }
        }

        var at = 0
        while at < all.count {
            let c = all[at]
            let next = at + 1 < all.count ? all[at + 1] : nil
            at += 1
            if let next, escapes(shell, c, quote, next) {
                text.append(c)
                text.append(next)
                word.append(next)
                at += 1
                continue
            }

            if let open = quote {
                text.append(c)
                if c == open, shell == .powerShell, next == open {
                    // "" inside "…" and '' inside '…' are one quote in PowerShell.
                    text.append(c)
                    word.append(c)
                    at += 1
                } else if c == open {
                    quote = nil
                } else {
                    word.append(c)
                }
                continue
            }

            if c == "\"" || c == "'" {
                quote = c
                any = true
                text.append(c)
                continue
            }

            if cuts.contains(c) {
                endWord()
                found.append((String(text), words))
                text = String.UnicodeScalarView()
                words = []
                if next == c {
                    at += 1
                }
                continue
            }

            text.append(c)
            if c.properties.isWhitespace {
                endWord()
            } else {
                word.append(c)
            }
        }

        endWord()
        found.append((String(text), words))
        return found
    }

    private static let cuts: Set<Unicode.Scalar> = [";", "\n", "\r", "|", "&", "(", ")", "{", "}", "`"]

    /// Whether c keeps the next character as it is, by the rules of the shell.
    private static func escapes(_ shell: GuardShell, _ c: Unicode.Scalar, _ quote: Unicode.Scalar?, _ next: Unicode.Scalar) -> Bool {
        let newLine = next == "\n" || next == "\r"
        switch shell {
        case .bash:
            guard c == "\\", quote != "'" else { return false }
            return quote == nil ? !newLine : (next == "\"" || next == "\\" || next == "$" || next == "`")
        case .powerShell:
            return c == "`" && quote != "'" && !newLine
        case .cmd:
            return false
        }
    }

    /// The shell a program runs its command in.
    private static func shellOf(_ name: String) -> GuardShell {
        switch name {
        case "pwsh", "powershell": return .powerShell
        case "cmd": return .cmd
        default: return .bash
        }
    }
}
