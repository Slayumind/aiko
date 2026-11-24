using System.Text.RegularExpressions;

namespace Aiko.Core.Tests;

/// The rules of the design system, read from the source of the window. A screen names tokens and
/// shared styles, so a change of the look is made in one place and nothing old stays behind.
public class DesignSystemTests
{
    private static readonly string App = Path.Combine(FindRepository(), "src", "Aiko.App");

    private static string FindRepository()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "src", "Aiko.App")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new DirectoryNotFoundException("src/Aiko.App");
    }

    private static IEnumerable<string> Sources(params string[] patterns) =>
        patterns.SelectMany(pattern => Directory.EnumerateFiles(App, pattern, SearchOption.AllDirectories))
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"));

    private static string Name(string path) => Path.GetRelativePath(App, path);

    /// Comments may name anything.
    private static string WithoutComments(string text) =>
        Regex.Replace(Regex.Replace(text, "<!--.*?-->", "", RegexOptions.Singleline), @"^\s*//.*$", "", RegexOptions.Multiline);

    private static void NoneMatch(string pattern, IEnumerable<string> files, params string[] allowed)
    {
        var found = files
            .Where(path => !allowed.Contains(Name(path)))
            .Where(path => Regex.IsMatch(WithoutComments(File.ReadAllText(path)), pattern))
            .Select(Name)
            .ToList();
        Assert.True(found.Count == 0, $"{pattern}: {string.Join(", ", found)}");
    }

    [Fact]
    public void Colours_are_written_only_among_the_tokens() =>
        NoneMatch("\"#[0-9A-Fa-f]{6,8}\"", Sources("*.xaml", "*.cs"), Path.Combine("Theme", "Tokens.xaml"));

    [Fact]
    public void Text_sizes_come_from_tokens() =>
        NoneMatch(@"FontSize\s*=\s*""?\d", Sources("*.xaml", "*.cs"), Path.Combine("Theme", "Tokens.xaml"));

    [Fact]
    public void Corners_are_never_rounded() =>
        NoneMatch("CornerRadius", Sources("*.xaml", "*.cs"));

    [Fact]
    public void Every_drawn_line_stands_on_whole_pixels()
    {
        NoneMatch(@"<Border\b[^>]*\b(BorderThickness=""(?!0"")|Height=""1""|Width=""1"")", Sources("*.xaml"), Path.Combine("Island", "IslandPanel.xaml"));
        NoneMatch(@"new Border\s*\{[^}]*\b(BorderThickness\s*=|Height\s*=\s*1\b|Width\s*=\s*1\b)", Sources("*.cs"));

        // A line is a Rule: a filled box of 1 unit is 1 or 2 pixels thick at 125% by where it falls.
        NoneMatch(@"new PixelBorder\s*\{[^}]*\b(Height|Width)\s*=\s*1\b", Sources("*.cs"));
        NoneMatch(@"<local:PixelBorder\b[^>]*\b(Height|Width)=""1""", Sources("*.xaml"));
    }

    /// Every icon of the window goes through Glyph, and every line of an icon or a mark is the token
    /// IconLine, 1 px (D-506). A thickness or an icon size typed as a number is refused.
    [Fact]
    public void Icon_lines_and_sizes_come_from_tokens()
    {
        var glyph = Path.Combine("Theme", "Glyph.cs");
        var allowed = new[]
        {
            glyph,
            Path.Combine("Theme", "Tokens.xaml"),

            // The badge of the tray icon is drawn for the taskbar at the size Windows asks for. Its
            // gap grows with the icon, and it is not a line of the window.
            "BadgeDrawing.cs",
        };
        NoneMatch(@"StrokeThickness\s*=\s*""?[\d.]", Sources("*.xaml", "*.cs"), allowed);
        NoneMatch(@"new Pen\([^,()]+,\s*[\d.]", Sources("*.cs"), allowed);

        // Only Glyph reads the icon set, so no icon is drawn at a size or with a line of its own.
        NoneMatch(@"\bIconSet\.", Sources("*.cs"), glyph, Path.Combine("Theme", "IconSet.cs"));
        NoneMatch(@"\(GlyphSize\)\s*[\d.]|\bSiteIcons\b", Sources("*.cs"), glyph);

        // The title bar of the window draws search, settings and the window buttons as hand marks of
        // 12, since the set has no twins for them. An icon of the set there is 12 too: the Office
        // icon at 16 stood out as bolder among them.
        NoneMatch(@"BarButton\(Glyph\.Draw\([^;]*GlyphSize\.(Medium|Large)", Sources("*.cs"));
    }

    [Fact]
    public void Every_token_is_in_use()
    {
        var tokens = Path.Combine(App, "Theme", "Tokens.xaml");
        var everything = string.Concat(Sources("*.xaml", "*.cs").Select(File.ReadAllText));
        var unused = Regex.Matches(File.ReadAllText(tokens), "x:Key=\"([^\"]+)\"")
            .Select(match => match.Groups[1].Value)
            .Where(key => Regex.Matches(everything, $@"(?<![\w]){Regex.Escape(key)}(?![\w])").Count < 2)
            .ToList();
        Assert.True(unused.Count == 0, string.Join(", ", unused));
    }

    /// The Office screens were built in parallel, and three of them drew the deck colours, the chip
    /// and the blocker mark each in their own way. Now one file shows Office data, so a deck colour
    /// or the blocker mark is named only there (D-476, D-486, D-494).
    [Fact]
    public void Deck_colours_and_the_blocker_mark_are_named_in_one_place()
    {
        var look = Path.Combine("Office", "OfficeLook.cs");
        NoneMatch(@"""Deck(Coral|Olive|Lime|Teal|Cyan|Sky|Steel|Indigo|Orchid|Lavender|Rose)""", Sources("*.cs"), look);
        NoneMatch(@"""road-barrier""", Sources("*.cs"), look, Path.Combine("Theme", "IconSet.cs"));
    }

    /// A chip is drawn from the style Chip of Controls.xaml and nowhere else (D-494).
    [Fact]
    public void Every_chip_comes_from_the_one_style() =>
        NoneMatch(@"Background\s*=\s*Tokens\.Brush\(""Raised""\),\s*Height\s*=\s*18\b", Sources("*.cs"));

    /// Two screens built in parallel each added the deck colours, and the merge kept both copies. The
    /// build does not see it; the window fails when it loads the tokens. A second copy also counts
    /// as a use in the test above, so a token added twice and used nowhere would pass it.
    [Fact]
    public void Every_token_is_written_once()
    {
        var tokens = Path.Combine(App, "Theme", "Tokens.xaml");
        var twice = Regex.Matches(File.ReadAllText(tokens), "x:Key=\"([^\"]+)\"")
            .GroupBy(match => match.Groups[1].Value)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToList();
        Assert.True(twice.Count == 0, string.Join(", ", twice));
    }
}
