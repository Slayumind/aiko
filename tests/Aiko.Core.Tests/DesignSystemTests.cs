using System.Text.RegularExpressions;

namespace Aiko.Core.Tests;

/// The rules of the design system, read from the source of the window. A screen names tokens and
/// shared styles, so a change of the look is made in one place and nothing old stays behind.
public class DesignSystemTests
{
    /// Insets and gaps come from the scale of Keyline: even numbers up to 16, then 20 and 24. One pixel is
    /// a line. A larger number puts a thing in its place, as the room for a mark in a corner, and is no gap.
    [Fact]
    public void Every_inset_and_gap_comes_from_the_scale()
    {
        // The dot of an update sits on the corner of the gear.
        string[] placed = [Path.Combine("Terminal", "TerminalPanel.cs")];
        var found =
            from path in Sources("*.cs", "*.xaml")
            where !placed.Contains(Name(path))
            from Match place in Regex.Matches(WithoutComments(File.ReadAllText(path)), @"Thickness(?: \w+ (?:=>?) new)?\(([^;]*?)\)|(?:Margin|Padding)""?(?: Value)?=""([\d.,\s-]+)""")
            from Match number in Regex.Matches(place.Groups[1].Value + place.Groups[2].Value, @"(?<![\w.]|[<>] )\d+(?![\w.])")
            let size = int.Parse(number.Value)
            where size == 28 || (size is > 1 and < 24 && (size % 2 == 1 || size is 18 or 22))
            select $"{Name(path)}: {place.Value}";
        Assert.Empty(found);
    }

    /// A label, a caption and the name of a property start with a small letter (Keyline, RULES); a head,
    /// a sentence and a name start with a capital. The settings had small labels and the Office capital ones.
    [Fact]
    public void Every_label_starts_with_a_small_letter()
    {
        string[] places =
        [
            @"(?:PlanLook\.Label|DocumentParts\.Head|\bSection|\bPair|\.Row|\.StateRow|SectionLabel)\((?:string\.Format\([^,]*,\s*)?Strings\.(\w+)",
            @"(?:SearchGroup\.\w+|_) => Strings\.(Search\w+)",
            @"Strings\.(OfficeProp\w+)",
            @"\(Strings\.(Guard\w+),", @"\(Strings\.(SpendHead\w+),",
            @"Strings\.(\w+)\}""[^>]*(?:SectionLabel|BlockLabel)",
        ];
        var names = Sources("*.cs", "*.xaml")
            .SelectMany(path => places.SelectMany(place => Regex.Matches(WithoutComments(File.ReadAllText(path)), place)))
            .Select(match => match.Groups[1].Value)
            .ToHashSet();
        Assert.True(names.Count > 40, $"{names.Count} labels");

        // Both languages are read from the table itself: the language of the process belongs to other tests.
        var table = Regex.Matches(File.ReadAllText(Path.Combine(SpecCases.Repository(), "src", "Aiko.Core", "Strings.cs")), @"\[""(\w+)""\] = \(""([^""]*)"", ""([^""]*)""")
            .ToDictionary(row => row.Groups[1].Value, row => new[] { row.Groups[2].Value, row.Groups[3].Value });
        var capital = names
            .Where(name => table[name].Any(words => char.IsUpper(words[0]) && !StartsWithName(words)))
            .Select(name => $"{name} «{table[name][1]}»")
            .ToList();
        Assert.True(capital.Count == 0, string.Join(", ", capital));
    }

    /// An agent is never only a word in a list or a choice: the file that writes its name draws its sign
    /// too (AIKO-721). A new place that names one takes AgentSign.
    [Fact]
    public void Every_place_that_names_an_agent_draws_its_sign()
    {
        var naming = Sources("*.cs").Where(path => Regex.IsMatch(WithoutComments(File.ReadAllText(path)), @"\b(?:agent|Claude|Codex)\??\.Name\b|SectionAccountOf")).ToList();
        Assert.NotEmpty(naming);
        Assert.Empty(naming.Where(path => !File.ReadAllText(path).Contains("AgentSign.", StringComparison.Ordinal)).Select(Name));
    }

    private static bool StartsWithName(string words) => new[] { "Aiko", "Claude", "OpenAI", "Codex" }.Any(words.StartsWith);

    private static readonly string App = Path.Combine(SpecCases.Repository(), "src", "Aiko.App");

    private static IEnumerable<string> Sources(params string[] patterns) =>
        SourceGuard.Files(App, patterns);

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

    /// Every hover goes through Hover (D-540): it fades over Motion.Hover and only brightens. A
    /// trigger on IsMouseOver changed a switch at once, and a name was underlined under the mouse.
    [Fact]
    public void Every_hover_goes_through_the_one_light()
    {
        NoneMatch(@"Property=""IsMouseOver""\s+Value=""True""", Sources("*.xaml"));
        NoneMatch(@"MouseEnter\s*\+=[^;]*TextDecorations", Sources("*.cs"));
    }

    /// What is not chosen goes under the veil of the light (Spotlight, D-609), never to a tone of
    /// its own: the rows of the Plan and the search went to BarTrack while a deck went under a veil.
    [Fact]
    public void What_is_not_chosen_goes_under_the_one_veil() =>
        NoneMatch(@"lit\s*\?\s*""\w+""\s*:\s*""\w+""|!lit\s*\?\s*""\w+""|\bDim\b\s*\)?\s*\{?\s*return\s+Tokens", Sources("*.cs"));
    /// The edge of every page of the Office is the token PageGutter, and the head of a screen stands
    /// in one place (OfficeParts.Head): four screens had an edge of 24 of their own and the head
    /// written five times, so one screen had two edges (D-609).
    [Fact]
    public void Office_screens_stand_on_the_one_edge() =>
        NoneMatch(@"const double Edge\b|Thickness\(Edge,\s*18", Sources("*.cs"));
    /// A word of a choice is drawn by BracketChoice.Option: chosen in brackets and ink, the others
    /// muted. The filters of the search had quiet words of their own.
    [Fact]
    public void Every_choice_among_words_draws_through_one_part() =>
        NoneMatch(@"Bracketed\([^;]*\?\s*""Ink""\s*:\s*""(Muted|QuietText)""", Sources("*.cs"), Path.Combine("Office", "OfficePlanView.cs"));
    /// A state is a sign from the one table (StateSigns, SignMark), never «[x]» typed by hand or a
    /// dot: the title of a done card, a shipped release and the account of an environment had their
    /// own. «[x] » of a choice in a list (D-493) is a tick, not a state.
    [Fact]
    public void Every_state_is_a_sign_of_the_one_table()
    {
        NoneMatch(@"Text\(""\[x\]""|""\[x\] ""\s*\+", Sources("*.cs"));
        NoneMatch(@"x:Name=""\w*(State|Signed)\w*""[^>]*<Ellipse|<Ellipse[^>]*x:Name=""\w*State", Sources("*.xaml"));
    }
    /// A folder is shown through PageLines.ShortPath, «~\…»: the bound folders of an environment
    /// were written whole while the folder of its Office was short.
    [Fact]
    public void A_folder_is_shown_short() =>
        NoneMatch(@"\bText\s*=\s*(folder|path|_folder)\b\s*[,;]", Sources("*.cs"));
    /// No value is an empty place (DESIGN): a dash or a word for nothing stood at an account and a session.
    [Fact]
    public void No_value_is_a_dash() =>
        NoneMatch(@"""—""", Sources("*.cs", "*.xaml"));

    /// A door for the checks (ForCheck, ForSnapshot, Try…) reads the private state of its class, so it
    /// lives in it; one that no check and no test opens is dead code.
    [Fact]
    public void Every_door_for_the_checks_is_opened()
    {
        var doors = SourceGuard.Files(SourceGuard.Folder("src", "Aiko.App"))
            .SelectMany(path => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(path), @"^    (?:public|internal) .*?\b(\w+For(?:Check|Snapshot)|Try[A-Z]\w+(?= \{ get))\b", System.Text.RegularExpressions.RegexOptions.Multiline))
            .Select(match => match.Groups[1].Value).Distinct().ToList();
        var users = string.Join('\n', new[] { SourceGuard.Folder("src", "Aiko.Checks"), SourceGuard.Folder("tests", "Aiko.App.Tests"), SourceGuard.Folder("src", "Aiko.App") }
            .SelectMany(folder => SourceGuard.Files(folder)).Select(File.ReadAllText));
        Assert.NotEmpty(doors);
        // In Aiko.App itself a door may pass on to a deeper one: its own line is the first use, that one the second.
        var closed = doors.Where(door => System.Text.RegularExpressions.Regex.Count(users, $@"\b{door}\b") < 2).ToList();
        Assert.True(closed.Count == 0, string.Join(", ", closed));
    }

    /// The thickness of a bar and the height of a line are tokens (BarThick, BarThin, LineShare):
    /// bars had 8, 6, 5, 4 and 2, and the line of the mockups was typed in four files.
    [Fact]
    public void Bars_and_lines_take_their_sizes_from_tokens()
    {
        NoneMatch(@"FlatBar\s*\{[^}]*Height\s*=\s*\d|FlatBar\(\)\s*\{[^}]*Height\s*=\s*\d|TrackHeight[^;=]*=\s*\d", Sources("*.cs"));
        NoneMatch(@"(?<![\w.])1\.45\b|LineHeight\s*=\s*""?\d", Sources("*.cs", "*.xaml"), Path.Combine("Theme", "Tokens.xaml"));
    }
    /// A floating list has no inner padding and its rows come from FloatingList: a menu, a
    /// drop-down, the choice of a repeat and the choices of the field each had their own (D-609).
    [Fact]
    public void Floating_lists_share_one_row()
    {
        var lists = Sources("ChoicePopup.cs", "OfficeParts.cs", "PaletteView.cs", "Controls.xaml");
        NoneMatch(@"_listFrame\.Padding|FloatingPanel[^>;]*Padding|Height=""(28|30)""|(?<!_button\.)Height\s*=\s*(28|30)\b", lists);
    }
    /// An action of the settings is a pair «key action» and a choice is words in brackets (D-558,
    /// D-493): the memory had a button filled with ink and segments with a ground.
    [Fact]
    public void No_button_is_filled_and_no_choice_is_a_segment() =>
        NoneMatch(@"[Bb]utton\w*\.Background\s*=\s*Tokens\.Brush\(""Ink""\)|""Segment(Bar)?""|Key=""Segment", Sources("*.cs", "*.xaml"));
    /// Text goes to the clipboard only through Copying, which answers whether it worked: six
    /// places copied in their own way and four said nothing when another program held it.
    [Fact]
    public void Every_copy_goes_through_one_seam() =>
        NoneMatch(@"Clipboard\.SetText", Sources("*.cs"), Path.Combine("Theme", "Copying.cs"));
    /// The tests find the repository in one place, SpecCases.Repository: five copies had their own
    /// rules for bin, obj and the marker they looked for.
    /// A mark is drawn by hand only in Marks, under its name, and only when the icon set has none:
    /// the plus, the lens and the cross were drawn again beside the icons of the set.
    [Fact]
    public void A_hand_mark_is_named_in_Marks() =>
        SourceGuard.NoneMatch(@"Marks\.Line\(|Geometry\.Parse\(""M", Sources("*.cs"), "Marks.cs");

    [Fact]
    public void The_guards_walk_the_sources_in_one_place() =>
        SourceGuard.NoneMatch(@"part is ""bin"" or ""obj""", SourceGuard.Files(SourceGuard.Folder("tests")), "SourceGuard.cs");

    [Fact]
    public void The_tests_find_the_repository_in_one_place()
    {
        var tests = Path.Combine(SpecCases.Repository(), "tests");
        var found = SourceGuard.Files(tests)
            .Where(path => Path.GetFileName(path) != "SpecCases.cs")
            .Where(path => File.ReadAllText(path).Contains("new DirectoryInfo(" + "AppContext.BaseDirectory)", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(found.Count == 0, string.Join(", ", found));
    }
    /// Three times of motion and no other (D-609): a press, a change of the screen, a hover. The
    /// rest of Motion are waits and rhythms. A time of an animation lives only in Motion: a change of
    /// the screen once took the time of the hover, and a drag, a panel and a mark had their own.
    [Fact]
    public void Motion_has_three_times_and_none_lives_elsewhere()
    {
        var motion = Path.Combine("Theme", "Motion.cs");
        var durations = Regex.Matches(File.ReadAllText(Path.Combine(App, motion)), @"static readonly Duration (\w+) = new\(TimeSpan\.FromMilliseconds\((.+)\)\);")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        static string Token(string name) => $"Tokens.Get<double>(\"{name}\")";
        Assert.Equal(new Dictionary<string, string>
        {
            ["Press"] = Token("MotionPress"),
            ["Screen"] = Token("MotionScreen"),
            ["Hover"] = Token("MotionHover"),
            ["LoaderBeat"] = "1200",
        }, durations);
        var tokens = File.ReadAllText(Path.Combine(App, "Theme", "Tokens.xaml"));
        Assert.Equal(["90", "180", "240"], Regex.Matches(tokens, @"x:Key=""Motion\w+"">(\d+)<").Select(m => m.Groups[1].Value));

        NoneMatch(@"new Duration\(|Duration\s*=\s*new|BeginTime\s*=\s*TimeSpan|new \w*Animation\w*\([^;]*TimeSpan\.", Sources("*.cs"), motion);
        NoneMatch(@"Motion\.(Expand|Settle|Slide|Unfold|Step|Pop)\b", Sources("*.cs", "*.xaml"));
    }

    /// A choice of the owner on a screen of the Office (a row, a step, a scale, a roll of the
    /// window, a group of the search) fades the screen into its new picture, never cuts (D-566):
    /// the scale of the Plan and the roll of the dashboard once forgot it.
    [Fact]
    public void Every_choice_on_an_Office_screen_fades()
    {
        var missing = new List<string>();
        foreach (var path in Sources("Office*View*.cs"))
        {
            var text = WithoutComments(File.ReadAllText(path));
            foreach (Match method in Regex.Matches(text, @"void (Select|Step|Rescale|Roll|Narrow)\([^)]*\)\s*\{(?<body>.*?)\n    \}", RegexOptions.Singleline))
            {
                if (!method.Groups["body"].Value.Contains("FadeNext()", StringComparison.Ordinal))
                {
                    missing.Add($"{Name(path)}: {method.Groups[1].Value}");
                }
            }
        }

        Assert.True(missing.Count == 0, string.Join(", ", missing));
    }

    /// A token with "brush": false has only its colour, "<name>Color". Asked as a brush by its bare
    /// name it is null, and the text drawn with it is not there: the percent at 50 % was empty.
    [Fact]
    public void A_colour_without_a_brush_is_never_asked_as_a_brush()
    {
        var tokens = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(App))!, "tools", "tokens.json");
        var bare = new List<string>();
        void Walk(System.Text.Json.JsonElement node)
        {
            if (node.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                if (node.TryGetProperty("brush", out var brush) && brush.ValueKind == System.Text.Json.JsonValueKind.False)
                {
                    bare.Add(node.GetProperty("name").GetString()!);
                }

                foreach (var property in node.EnumerateObject())
                {
                    Walk(property.Value);
                }
            }
            else if (node.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var item in node.EnumerateArray())
                {
                    Walk(item);
                }
            }
        }

        Walk(System.Text.Json.JsonDocument.Parse(File.ReadAllText(tokens)).RootElement);
        Assert.NotEmpty(bare);
        NoneMatch("\"(" + string.Join("|", bare) + ")\"", Sources("*.cs", "*.xaml"));
    }

    /// A colour is a token, written as "#…" or as bytes: the blocks of a command line had a palette
    /// of their own in bytes, and the guard read only "#…". The tray and the badge draw on a taskbar
    /// that may be light, so their own see-through greys are allowed there and only there.
    [Fact]
    public void Colours_are_written_only_among_the_tokens()
    {
        NoneMatch("\"#[0-9A-Fa-f]{6,8}\"", Sources("*.xaml", "*.cs"), Path.Combine("Theme", "Tokens.xaml"));
        NoneMatch(@"Color\.FromA?Rgb\(\s*0x|Brush\(\s*0x|(?<!&\s?)\b0x[0-9A-Fa-f]{6}\b", Sources("*.cs"), "BadgeDrawing.cs", "RingDrawing.cs");
    }

    /// Keyline draws no dashed or dotted lines: an empty place is a slot or a hatching, a ring with
    /// no data is a thin solid ring. WPF's own dotted focus is replaced too (AppLook).
    [Fact]
    public void Nothing_is_dashed() =>
        NoneMatch(@"StrokeDashArray|DashStyle\b|DashStyles\.", Sources("*.xaml", "*.cs"));

    /// Capitals are the voice of the head and of nothing else (D-518): a part that turns words into
    /// capitals on the way to the screen is refused outside Head.
    [Fact]
    public void Only_the_head_writes_in_capitals() =>
        NoneMatch(@"(?<!char)\.ToUpper(Invariant)?\(|CharacterCasing\.Upper|Typography\.Capitals|FontCapitals\.", Sources("*.xaml", "*.cs"), Path.Combine("Theme", "Head.cs"));

    [Fact]
    public void Text_sizes_come_from_tokens() =>
        NoneMatch(@"FontSize\s*=\s*""?\d", Sources("*.xaml", "*.cs"), Path.Combine("Theme", "Tokens.xaml"));

    /// A context menu wraps any element that is not a menu item or a separator in a row of full
    /// height: a plain line came with an empty row under it. A line in a menu is a Separator.
    [Fact]
    public void A_line_in_a_menu_is_a_separator() =>
        NoneMatch(@"\.Items\.Add\((OfficeParts\.ListLine|new Rule)\b", Sources("*.cs"));

    /// A radius of zero is allowed: WindowChrome rounds a window by default, and the Office windows
    /// set it to zero to stay square.
    [Fact]
    public void Corners_are_never_rounded() =>
        NoneMatch(@"CornerRadius(?!\s*=\s*new CornerRadius\(0\)|\(0\))", Sources("*.xaml", "*.cs"));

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

        // The title bar of the window draws its icons of the set at 16, as the mockups of the day
        // screens have them (D-549): the sections, the search and the gear, one size for the whole
        // row, so none stands out as bolder. The window buttons stay hand marks of 10.
        NoneMatch(@"BarButton\(Glyph\.Draw\([^;]*GlyphSize\.(Small|Large)", Sources("*.cs"));
        NoneMatch(@"GlyphSize\.(Small|Large)|Stretch\s*=\s*Stretch\.Uniform", TitleBar());

        // Every window closes by the same cross: the hand mark of the main title bar. The bar of a
        // card or a release keeps its actions at 16, as the approved mockup has them.
        NoneMatch(@"""M0,0 L10,10 M10,0 L0,10""", Sources("*.cs"), Path.Combine("Theme", "Marks.cs"));
        NoneMatch(@"IconAction\(""cross""(?![^;]*ActionSize\.Row)", Sources("*.cs"));
    }

    /// The files that draw the title bar row of the main window.
    private static IEnumerable<string> TitleBar() =>
        Sources("TerminalPanel.cs", "TerminalPanel.TitleBar.cs", "FirstRunHost.cs");

    /// Five screens had five icon buttons of their own sizes, and the archive went red at once while
    /// the bars faded. Now one part draws them, its squares are tokens, and every hover fades.
    [Fact]
    public void Icon_actions_come_from_one_part()
    {
        var widgets = Path.Combine("Theme", "Widgets.cs");
        NoneMatch(@"\b(width|height):\s*\d", Sources("*.cs"));
        NoneMatch(@"OfficeHeader\.(Action|Off)\(", Sources("*.cs"));

        // A hover that jumps: a background or a layer set at once under the mouse.
        NoneMatch(@"Mouse(Enter|Leave)\s*\+=\s*\([^)]*\)\s*=>\s*[\w.]+\.(Background|Opacity)\s*=", Sources("*.cs"));
        NoneMatch(@"Mouse(Enter|Leave)\s*\+=\s*\([^)]*\)\s*=>\s*[\w.]+\.Brush\s*=", Sources("*.cs"), widgets);

        // A text that snaps to another colour under the mouse: Widgets.FadeOnHover fades it.
        NoneMatch(@"Mouse(Enter|Leave)\s*\+=\s*\([^)]*\)\s*=>\s*[\w.]+\.Foreground\s*=", Sources("*.cs"));
        NoneMatch(@"Mouse(Enter|Leave)\s*\+=\s*\([^)]*\)\s*=>\s*\{[^}]*\.Foreground\s*=", Sources("*.cs"));
        NoneMatch(@"(?s)<Style[^>]*TargetType=""Button""((?!</Style>).)*IsMouseOver""\s+Value=""True"">\s*<Setter\s+Property=""Foreground""", Sources("*.xaml"));

        // A button with a square of its own: the squares are the tokens of IconAction. A text
        // button with a style keeps its own height.
        NoneMatch(@"new Button\s*\{(?![^}]*Style\s*=)[^}]*\b(Width|Height)\s*=\s*\d", Sources("*.cs"), widgets);

        // A button inside a row made bigger or smaller by hand: the size of the square chooses
        // its icon (D-536), so a row never gets an icon of 16 again.
        NoneMatch(@"\bglyph:\s*GlyphSize", Sources("*.cs"));
        NoneMatch(@"face\.(Width|Height)\s*=", Sources("*.cs"));
        NoneMatch(@"""IconButton""", Sources("*.cs", "*.xaml"));
    }

    /// A held pair is written "Space 0.5s", which names no key: the question before a quit did not
    /// hear Space. The key of a pair is asked from the pair.
    [Fact]
    public void The_key_of_a_pair_is_not_read_from_its_label() =>
        NoneMatch(@"KeyOf\([\w.]*Pair\.Key\)", Sources("*.cs"));

    /// The one hover (D-540): under the mouse words and icons grow brighter, and nothing lays a
    /// ground. A ground means "chosen", so a hover ground made a lit row look chosen and put a
    /// second plate under the cross of a lit row.
    [Fact]
    public void Hover_never_lays_a_ground()
    {
        var hover = Path.Combine("Theme", "Hover.cs");
        NoneMatch(@"\bHoverLayer\b", Sources("*.cs", "*.xaml"));
        NoneMatch(@"Storyboard\.TargetName=""Hover""", Sources("*.xaml"));
        NoneMatch(@"IsHighlighted""\s+Value=""True""\s*>\s*<Setter[^>]*Background", Sources("*.xaml"));

        // A ground that fades in with the mouse, written by hand instead of Hover.
        NoneMatch(@"Mouse(Enter|Leave)\s*\+=[^;]*OpacityProperty", Sources("*.cs"), hover, Path.Combine("Theme", "Widgets.cs"));
        NoneMatch(@"\bFadeHover\b", Sources("*.cs", "*.xaml"));

        // A colour that fades with the mouse, written by hand instead of Widgets.FadeOnHover: the
        // cross of a linked session jumped from quiet to ink, two steps at once.
        NoneMatch(@"Mouse(Enter|Leave)\s*\+=[^;]*ColorProperty", Sources("*.cs"), hover, Path.Combine("Theme", "Widgets.cs"));

        // The sign before a typed line is Widgets.PromptSign: the search typed it into its text.
        NoneMatch(@"""›", Sources("*.cs"), Path.Combine("Theme", "Widgets.cs"));

        // The pale of what cannot be used now is the token OffOpacity: five places typed 0.45.
        NoneMatch(@"(?<![\w.])0\.45\b", Sources("*.cs"), Path.Combine("Theme", "IconSet.cs"));

        // A state told by a typed opacity: the chip of the agents was half bright when not chosen,
        // a locked step of the checklist had 0.55. A state takes a tone or the token OffOpacity.
        NoneMatch(@"Opacity\s*=[^;]*\?[^;]*(?<![\w.])0\.\d+", Sources("*.cs"));
        // The same in XAML: a disabled button had 0.5, a disabled tick 0.45 typed.
        NoneMatch(@"Opacity""?\s*(Value)?=""0\.\d+""", Sources("*.xaml"), Path.Combine("Theme", "Tokens.xaml"));

        // Curves and drag numbers live in Motion: two drags had their own copies of them.
        NoneMatch(@"new (Quadratic|Cubic|Sine|Quartic|Exponential|Back|Elastic|Bounce|Circle|Power)Ease\b", Sources("*.cs"), Path.Combine("Theme", "Motion.cs"));
        NoneMatch(@"const double (StartDistance|Tilt|PaleOpacity)\b", Sources("*.cs"));

        // One time for every hover: no number of its own in a storyboard.
        NoneMatch(@"Duration=""0:0:0\.\d+""", Sources("*.xaml"));
    }

    /// Brightness says "under the mouse" (D-540), so a state is never told by a brighter icon: the
    /// play of a card in Today looked like a button stuck under the mouse.
    [Fact]
    public void Icon_actions_keep_one_tone() =>
        NoneMatch(@"IconAction\([^;]*tone:\s*""Ink""", Sources("*.cs"));

    /// The Office screens drew their columns, rows and empty words each in their own way: three left
    /// edges, two line colours, three row steps and three widths of "empty" (D-518).
    [Fact]
    public void Office_columns_and_rows_come_from_one_place()
    {
        var office = Sources("*.cs").Where(path => Name(path).StartsWith("Office" + Path.DirectorySeparatorChar, StringComparison.Ordinal)).ToList();
        var parts = Path.Combine("Office", "OfficeParts.cs");

        // A line is never the hover token, and no Office screen draws a column divider of its own.
        NoneMatch(@"new Rule\s*\{[^}]*""HoverLayer""", Sources("*.cs"));
        NoneMatch(@"new Rule\s*\{[^}]*Orientation\.Vertical[^}]*HorizontalAlignment", office, parts);

        // Every row of a column takes the one row padding; every empty column says it in one part.
        NoneMatch(@"OfficeParts\.Row\([^;]*new Thickness", Sources("*.cs"));
        NoneMatch(@"static TextBlock (Empty|Quiet)\(", Sources("*.cs"), parts);

        // The inset of a side panel is the tokens PanelSide and PanelTop: four panels typed 16 and 18.
        NoneMatch(@"const double (Side|Top)\s*=\s*\d", office);

        // An empty state built by hand: four screens had four sizes, tones and widths of it.
        NoneMatch(@"\.MaxWidth\s*=\s*(420|520)\b", office, parts);

        // The page edge is the token PageGutter: no page of the Office types the old edges again. The
        // panel of a new deck floats over the page and has the inside of a list that floats.
        NoneMatch(@"new Thickness\((14|16|22), \d+, \1,", office, Path.Combine("Office", "OfficeNewDeckPanel.cs"));

        // The question before a step for good is one panel, at a height from the tokens.
        NoneMatch(@"new FloatingPanel\s*\{[^}]*Width\s*=\s*420", office, Path.Combine("Office", "OfficeFields.cs"));
    }

    /// The label of a section is a quiet word in lower case, in the settings as in the Office
    /// (D-518). A label typed in capitals is refused; the head of a column has a capital letter only.
    [Fact]
    public void No_label_is_written_in_capitals()
    {
        var strings = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(App))!, "tools", "strings.json");
        var shouted = System.Text.Json.JsonDocument.Parse(File.ReadAllText(strings)).RootElement.EnumerateArray()
            .Where(entry => entry[1].EnumerateArray().Any(value =>
            {
                // The holes of a format, such as {1:MMMM}, are not words.
                var text = Regex.Replace(value.GetString() ?? "", @"\{[^}]*\}", "");
                var letters = text.Where(char.IsLetter).ToList();
                return letters.Count >= 4 && letters.All(char.IsUpper);
            }))
            .Select(entry => entry[0].GetString())
            .ToList();
        Assert.True(shouted.Count == 0, string.Join(", ", shouted));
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
        // The terminal takes its colours of ANSI from the same hues of the palette; it shows no deck.
        NoneMatch(@"""Deck(Coral|Olive|Lime|Green|Teal|Cyan|Sky|Indigo|Orchid|Rose)""", Sources("*.cs"), look, Path.Combine("Terminal", "TerminalColors.cs"));
        NoneMatch(@"""road-barrier""", Sources("*.cs"), look, Path.Combine("Theme", "IconSet.cs"));
    }

    /// A token that left the design system was still asked for by name, and only the running window
    /// saw it. Every token named in the code is in Tokens.xaml, and every deck colour has a brush.
    [Fact]
    public void Every_token_named_in_the_code_exists()
    {
        var tokens = Regex.Matches(File.ReadAllText(Path.Combine(App, "Theme", "Tokens.xaml")), "x:Key=\"([^\"]+)\"")
            .Select(match => match.Groups[1].Value)
            .ToHashSet();
        var missing = Sources("*.cs")
            .SelectMany(file => Regex.Matches(File.ReadAllText(file), @"Tokens\.(?:Brush|Colour)\(""(\w+)""\)|""(Deck[A-Z]\w*)""")
                .Select(match => match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value)
                .Where(name => !tokens.Contains(name) && !tokens.Contains(name + "Color"))
                .Select(name => Path.GetFileName(file) + ": " + name))
            .ToList();
        Assert.True(missing.Count == 0, string.Join(", ", missing));

        var look = File.ReadAllText(Path.Combine(App, "Office", "OfficeLook.cs"));
        Assert.All(Aiko.Core.Office.OfficeDecks.Colors.Where(color => color != "muted"), color => Assert.Contains($"\"{color}\" => ", look));
    }

    /// A chip is drawn from the style Chip of Controls.xaml and nowhere else (D-494). The style is
    /// for a PixelBorder, so its ground stands on whole pixels: a plain Border of 18 units is 22.5
    /// px at 125%, and its top and bottom edge blurred. WPF refuses the style on a plain Border.
    [Fact]
    public void Every_chip_comes_from_the_one_style()
    {
        NoneMatch(@"Background\s*=\s*Tokens\.Brush\(""Raised""\),\s*Height\s*=\s*18\b", Sources("*.cs"));
        NoneMatch(@"new Border\s*\{[^}]*""Chip""", Sources("*.cs"));
        NoneMatch(@"<Border\b[^>]*StaticResource Chip\}", Sources("*.xaml"));
        Assert.Matches(@"x:Key=""Chip"" TargetType=""local:PixelBorder""", File.ReadAllText(Path.Combine(App, "Theme", "Controls.xaml")));
    }

    /// A choice is text, "[x]" or "[ ]", in the settings as in the Office (D-493): no drawn boxes.
    [Fact]
    public void Every_choice_is_a_text_tick()
    {
        var controls = File.ReadAllText(Path.Combine(App, "Theme", "Controls.xaml"));
        var body = Regex.Match(controls, @"<Style x:Key=""Tick"".*?\n  </Style>", RegexOptions.Singleline).Value;
        Assert.Matches("""Text="\[" /><Run x:Name="Sign" Text=" " Foreground="\{StaticResource Positive\}" /><Run Text="\]" />""", body);
        Assert.Contains(@"TargetName=""Sign"" Property=""Text"" Value=""x""", body);
        Assert.DoesNotContain("PixelBorder", body);
    }

    /// What a person pressed, moved or saved lands with a spice of Keyline or a soft curve: nothing in
    /// the window goes past its place and comes back.
    [Fact]
    public void Nothing_in_the_window_springs() => NoneMatch(@"\bSpring\b", Sources("*.cs"));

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

    /// Every colour of words reads on both grounds of the window, Background and a chosen row on
    /// Raised: contrast 4.5 or more by WCAG. The data colours name decks and the terminal draws its
    /// sixteen colours from them and from the colours of words, so they are held to the same line.
    [Fact]
    public void Colours_of_words_read_on_both_grounds()
    {
        var xaml = File.ReadAllText(Path.Combine(App, "Theme", "Tokens.xaml"));
        var colours = Regex.Matches(xaml, @"<Color x:Key=""(\w+)Color"">#FF([0-9A-F]{6})</Color>")
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
        var words = new[] { "Ink", "Muted", "QuietText", "Positive", "Caution", "Destructive", "LimitNear" }
            .Concat(colours.Keys.Where(name => name.StartsWith("Data", StringComparison.Ordinal)))
            .ToList();
        Assert.Contains("DataViolet", words);
        var weak = (from name in words
                    from ground in new[] { "Background", "Raised" }
                    let ratio = Contrast(colours[name], colours[ground])
                    where ratio < 4.5
                    select $"{name} on {ground}: {ratio:F2}").ToList();
        Assert.True(weak.Count == 0, string.Join(", ", weak));
    }

    /// The window is 480 at its narrowest, and its stage is less. The panel of a new deck and the question
    /// before quitting had a width of their own and went past the edge: a wide thing takes a maximum.
    [Fact]
    public void Nothing_wide_has_a_fixed_width() =>
        NoneMatch(@"\bWidth = [3-9]\d\d\b|\bWidth=""[3-9]\d\d""", Sources("*.cs", "*.xaml"));

    private static double Contrast(string a, string b)
    {
        double Light(string hex)
        {
            double Channel(int at)
            {
                var value = Convert.ToInt32(hex.Substring(at, 2), 16) / 255.0;
                return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
            }

            return 0.2126 * Channel(0) + 0.7152 * Channel(2) + 0.0722 * Channel(4);
        }

        var (high, low) = (Math.Max(Light(a), Light(b)), Math.Min(Light(a), Light(b)));
        return (high + 0.05) / (low + 0.05);
    }
}
