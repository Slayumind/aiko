using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aiko.Core.Tests;

/// Every string of tools/strings.json is shown somewhere: by the window of Windows or of the Mac.
/// Fifteen were left of the column view of decks and of screens that went (D-549, D-579, D-609).
public class StringsUseTests
{
    [Fact]
    public void Every_string_is_used_by_one_of_the_two_windows()
    {
        var root = SpecCases.Repository();
        var keys = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "tools", "strings.json"))).RootElement
            .EnumerateArray().Select(entry => entry[0].GetString()!).ToList();
        string Read(string folder, params string[] patterns) => string.Concat(patterns.SelectMany(pattern =>
            Directory.EnumerateFiles(Path.Combine(root, folder), pattern, SearchOption.AllDirectories)
                .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj" or ".build"))
                .Where(path => Path.GetFileName(path) is not ("Strings.cs" or "Strings.swift"))
                .Select(File.ReadAllText)));
        var used = Read("src", "*.cs", "*.xaml") + Read("mac", "*.swift", "*.sh");
        var unused = keys.Where(key => !Regex.IsMatch(used, $@"\b({key}|{char.ToLowerInvariant(key[0])}{key[1..]})\b")).ToList();
        Assert.True(unused.Count == 0, string.Join(", ", unused));
    }
}