using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aiko.Core.Tests;

/// tools/tokens.json is the one source of the design values (D-593): the windows on both systems
/// take them from the blocks tools/tokens.py writes, and no value lives outside those blocks.
public class TokensSourceTests
{
    private static readonly string Root = SpecCases.Repository();
    private static readonly string Xaml = File.ReadAllText(Path.Combine(Root, "src", "Aiko.App", "Theme", "Tokens.xaml"));
    private static readonly string Swift = File.ReadAllText(Path.Combine(Root, "mac", "Sources", "AikoMac", "Theme.swift"));

    private static IEnumerable<JsonElement> Tokens() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Root, "tools", "tokens.json"))).RootElement.GetProperty("tokens").EnumerateArray();

    private static string Number(JsonElement size) => size.GetDouble().ToString(CultureInfo.InvariantCulture);

    [Fact]
    public void Every_value_of_the_source_is_in_both_windows()
    {
        List<string> missing = [];
        foreach (var token in Tokens())
        {
            var name = token.GetProperty("name").GetString()!;
            var camel = char.ToLowerInvariant(name[0]) + name[1..];
            var windows = !token.TryGetProperty("only", out var only) || only.GetString() != "mac";
            if (token.TryGetProperty("color", out var color))
            {
                var argb = color.GetString()!;
                var (a, rgb) = (argb[1..3], argb[3..]);
                var swift = $"static let {camel} = Rgba(0x{rgb[..2]}, 0x{rgb[2..4]}, 0x{rgb[4..]}{(a == "FF" ? "" : $", alpha: 0x{a} / 255.0")})";
                if (windows && !Xaml.Contains($"<Color x:Key=\"{name}Color\">{argb}</Color>", StringComparison.Ordinal))
                {
                    missing.Add("xaml " + name);
                }

                if (!Swift.Contains(swift, StringComparison.Ordinal))
                {
                    missing.Add("swift " + name);
                }
            }
            else
            {
                var size = Number(token.GetProperty("size"));
                if (windows && !Xaml.Contains($"<sys:Double x:Key=\"{name}\">{size}</sys:Double>", StringComparison.Ordinal))
                {
                    missing.Add("xaml " + name);
                }

                if (!Regex.IsMatch(Swift, $@"static let {camel}: (CGFloat|Double) = {Regex.Escape(size)}\n"))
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

    private static string Outside(string text, string begin, string end)
    {
        var start = text.IndexOf(begin, StringComparison.Ordinal);
        var stop = text.IndexOf(end, StringComparison.Ordinal);
        Assert.True(start >= 0 && stop > start, "no marks " + begin);
        return text[..start] + text[stop..];
    }
}
