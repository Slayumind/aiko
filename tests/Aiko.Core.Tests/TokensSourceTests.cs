using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aiko.Core.Tests;

/// tools/tokens.json comes from keyline, the design system (D-618), and is the one list of the design
/// values here (D-593): the windows on both systems take them from the blocks tools/tokens.py
/// writes, and no value lives outside those blocks.
public class TokensSourceTests
{
    private static readonly string Root = SpecCases.Repository();
    private static readonly string Xaml = File.ReadAllText(Path.Combine(Root, "src", "Aiko.App", "Theme", "Tokens.xaml"));
    private static readonly string Swift = File.ReadAllText(Path.Combine(Root, "mac", "Sources", "AikoMac", "Theme.swift"));

    private static IEnumerable<JsonElement> Tokens() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "tools", "tokens.json"))).RootElement.GetProperty("tokens").EnumerateArray();

    private static string? Number(JsonElement token)
    {
        foreach (var kind in new[] { "size", "share", "time" })
        {
            if (token.TryGetProperty(kind, out var value))
            {
                return value.GetDouble().ToString(CultureInfo.InvariantCulture);
            }
        }

        return null;
    }

    /// A colour that left the design system leaves the names of the Mac too. Windows says so when it
    /// builds; the Mac is built elsewhere and later.
    [Fact]
    public void Every_swatch_the_mac_names_is_a_token()
    {
        var made = Regex.Matches(Swift, @"static let (\w+) = Rgba").Select(match => match.Groups[1].Value).ToHashSet();
        var named = Regex.Matches(Swift, @"Swatch\.(\w+)").Select(match => match.Groups[1].Value).Distinct();
        Assert.DoesNotContain(named, name => !made.Contains(name));
    }

    /// The lists are made elsewhere, so an edit by hand here would be lost with the next export.
    [Theory]
    [InlineData("tokens.json", "\"tokens\": [\n", "\n  ]")]
    [InlineData("faces.json", "\"faces\": {\n", "\n  }")]
    public void The_list_is_as_the_design_system_wrote_it(string name, string begin, string end)
    {
        var text = File.ReadAllText(Path.Combine(Root, "tools", name)).ReplaceLineEndings("\n");
        var start = text.IndexOf(begin, StringComparison.Ordinal) + begin.Length;
        var rows = text[start..text.LastIndexOf(end, StringComparison.Ordinal)];
        var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(rows)))[..16];
        Assert.Equal(JsonDocument.Parse(text).RootElement.GetProperty("hash").GetString(), hash);
    }

    /// The curves live in both cores, which know nothing of the windows, so they are compared.
    [Fact]
    public void The_curves_of_motion_are_the_curves_of_the_list()
    {
        var curves = Tokens().Where(t => t.TryGetProperty("curve", out _)).ToDictionary(
            t => t.GetProperty("name").GetString()!,
            t => string.Join(", ", t.GetProperty("curve").EnumerateArray().Select(v => v.GetDouble().ToString(CultureInfo.InvariantCulture))));
        var core = File.ReadAllText(Path.Combine(Root, "src", "Aiko.Core", "CubicBezier.cs"));
        var motion = File.ReadAllText(Path.Combine(Root, "src", "Aiko.App", "Theme", "Motion.cs"));
        Assert.Equal(["CurveExit", "CurveStandard"], curves.Keys.Order());
        Assert.Contains($"Standard = new({curves["CurveStandard"]});", core);
        Assert.Contains($"Exit {{ get; }} = Freeze(new BezierEase(new CubicBezier({curves["CurveExit"]})));", motion);
    }

    [Fact]
    public void Every_value_of_the_source_is_in_both_windows()
    {
        List<string> missing = [];
        foreach (var token in Tokens())
        {
            var name = token.GetProperty("name").GetString()!;
            var camel = char.ToLowerInvariant(name[0]) + name[1..];
            var only = token.TryGetProperty("only", out var system) ? system.GetString() : null;
            var (windows, mac) = (only != "mac", only != "windows");
            if (token.TryGetProperty("color", out var color))
            {
                var argb = color.GetString()!;
                var (a, rgb) = (argb[1..3], argb[3..]);
                var swift = $"static let {camel} = Rgba(0x{rgb[..2]}, 0x{rgb[2..4]}, 0x{rgb[4..]}{(a == "FF" ? "" : $", alpha: 0x{a} / 255.0")})";
                if (windows && !Xaml.Contains($"<Color x:Key=\"{name}Color\">{argb}</Color>", StringComparison.Ordinal))
                {
                    missing.Add("xaml " + name);
                }

                if (mac && !Swift.Contains(swift, StringComparison.Ordinal))
                {
                    missing.Add("swift " + name);
                }
            }
            else if (Number(token) is { } size)
            {
                if (windows && !Xaml.Contains($"<sys:Double x:Key=\"{name}\">{size}</sys:Double>", StringComparison.Ordinal))
                {
                    missing.Add("xaml " + name);
                }

                if (mac && !Regex.IsMatch(Swift, $@"static let {camel}: (CGFloat|Double) = {Regex.Escape(size)}\n"))
                {
                    missing.Add("swift " + name);
                }
            }
        }

        Assert.True(missing.Count == 0, string.Join(", ", missing));
    }

    [Fact]
    public void No_window_holds_a_value_outside_the_blocks_of_the_source()
    {
        // The black of the shadow is the one colour written by hand: it is not a colour of the window.
        var xaml = Outside(Xaml, "<!-- BEGIN tools/tokens.py", "<!-- END tools/tokens.py");
        Assert.DoesNotContain(Regex.Matches(xaml, "#[0-9A-Fa-f]{6,8}").Select(m => m.Value), v => v != "#FF000000");
        Assert.DoesNotMatch(@"<sys:Double", xaml);

        var swift = Outside(Outside(Swift, "// BEGIN tools/tokens.py: do not edit by hand (colours)", "// END tools/tokens.py (colours)"),
            "// BEGIN tools/tokens.py: do not edit by hand (sizes)", "// END tools/tokens.py (sizes)");
        Assert.DoesNotMatch(@"static let \w+ = Rgba\(", swift);
    }

    /// The core of the Mac keeps the colours of the ring as numbers, where the generator does not
    /// write. A new ground or a new grey must not leave the old one there, so a whole colour in a
    /// Swift file is held to its token here, and one with no token fails.
    [Fact]
    public void The_colours_of_the_ring_on_the_Mac_are_the_colours_of_the_list()
    {
        var names = new Dictionary<string, string>
        {
            ["plate"] = "Background",
            ["noData"] = "BarTrack",
            ["normal"] = "Positive",
            ["caution"] = "Caution",
            ["critical"] = "Destructive",
            ["muted"] = "Muted",
            ["ink"] = "Ink",
            ["limitNear"] = "LimitNear",
        };
        var colours = Tokens().Where(t => t.TryGetProperty("color", out _))
            .ToDictionary(t => t.GetProperty("name").GetString()!, t => t.GetProperty("color").GetString()!);
        var found = Directory.EnumerateFiles(Path.Combine(Root, "mac", "Sources"), "*.swift", SearchOption.AllDirectories)
            .Where(file => Path.GetFileName(file) != "Theme.swift")
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"(?:let (\w+) = )?Rgba\(0x(\w\w), 0x(\w\w), 0x(\w\w)\)"))
            .Select(match => (Name: match.Groups[1].Value, Colour: $"#FF{match.Groups[2].Value}{match.Groups[3].Value}{match.Groups[4].Value}"))
            .ToList();
        var stray = found.Where(value => !names.TryGetValue(value.Name, out var token) || colours[token] != value.Colour).ToList();
        Assert.True(stray.Count == 0, string.Join(", ", stray));
        Assert.Equal(names.Keys.Order(), found.Select(value => value.Name).Order());
    }

    private static string Outside(string text, string begin, string end)
    {
        var start = text.IndexOf(begin, StringComparison.Ordinal);
        var stop = text.IndexOf(end, StringComparison.Ordinal);
        Assert.True(start >= 0 && stop > start, "no marks " + begin);
        return text[..start] + text[stop..];
    }
}
