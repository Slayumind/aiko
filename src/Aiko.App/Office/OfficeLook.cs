using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using Aiko.Core;
using Aiko.Core.Office;
using static Aiko.App.Widgets;

namespace Aiko.App;

/// How every Office screen shows the data the same way: the colour and the icon of a deck, the
/// chip (D-476, D-494), the blocker mark (D-486), the words of statuses and types, a number of
/// cards in words and dates in the language of the window. A screen takes these from here, so
/// the deck list, the deck, the card, focus, roadmap and archive cannot drift apart.
static class OfficeLook
{
    /// The brush of one of the thirteen deck colours (D-476). An unknown name is muted: a deck
    /// never takes a status colour.
    public static Brush DeckBrush(string? color) => Tokens.Brush(color?.ToLowerInvariant() switch
    {
        "coral" => "DeckCoral",
        "olive" => "DeckOlive",
        "lime" => "DeckLime",
        "teal" => "DeckTeal",
        "cyan" => "DeckCyan",
        "sky" => "DeckSky",
        "steel" => "DeckSteel",
        "indigo" => "DeckIndigo",
        "orchid" => "DeckOrchid",
        "lavender" => "DeckLavender",
        "rose" => "DeckRose",
        "foreground" => "Ink",
        _ => "Muted",
    });

    /// The icon of a deck in its colour. A key that is not in the set falls back to the plain one;
    /// a card without a deck has the plain one in quiet text.
    public static GlyphMark DeckIcon(OfficeDeck? deck, GlyphSize size) => deck is null
        ? Glyph.Draw("modules", size, "QuietText")
        : Glyph.Draw(Glyph.Has(deck.Icon) ? deck.Icon : "modules", size, DeckBrush(deck.Color));

    /// The icon of a deck at the start of a row, with the deck name as its tip.
    public static FrameworkElement DeckMark(OfficeDeck? deck)
    {
        var icon = DeckIcon(deck, GlyphSize.Medium);
        icon.VerticalAlignment = VerticalAlignment.Top;
        icon.Margin = new Thickness(0, 1, 0, 0);
        if (deck is not null)
        {
            icon.ToolTip = deck.Name;
        }

        return icon;
    }

    /// The one chip of the window (D-494), from the style Chip of Controls.xaml that the settings
    /// use too: Raised ground, Ink text 11, 18 high, 6 inside, no line.
    public static PixelBorder Chip(UIElement content) => new() { Style = OfficeParts.StyleOf("Chip"), Child = content };

    public static PixelBorder Chip(string text) => Chip(new TextBlock { Text = text, Style = OfficeParts.StyleOf("ChipText") });

    /// One line of text that may be cut with an ellipsis, with a chip 8 to the right of it. The chip
    /// stays whole and right after the text, also when the text is cut (D-494).
    public static FrameworkElement WithChip(TextBlock text, string? chip)
    {
        text.TextTrimming = TextTrimming.CharacterEllipsis;
        text.TextWrapping = TextWrapping.NoWrap;
        if (chip is null)
        {
            return text;
        }

        var row = new ChipRow();
        row.Children.Add(text);
        row.Children.Add(Chip(chip));
        return row;
    }

    /// Text that wraps, with a chip glued to its last word, so the chip never starts a line (D-494).
    public static TextBlock WrappedWithChip(string text, string? chip, string tone, IEnumerable<Inline>? before = null)
    {
        var block = new TextBlock
        {
            FontFamily = Tokens.Mono,
            FontSize = Tokens.Get<double>("TextBody"),
            Foreground = Tokens.Brush(tone),
            TextWrapping = TextWrapping.Wrap,
        };

        // The line of the mockups, 1.45 of the text: a chip of 18 fits in it and does not push
        // its line apart from the others.
        block.LineHeight = Math.Round(block.FontSize * 1.45);
        block.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        if (before is not null)
        {
            block.Inlines.AddRange(before);
        }

        if (string.IsNullOrEmpty(chip))
        {
            block.Inlines.Add(new Run(text));
            return block;
        }

        var cut = text.LastIndexOf(' ') + 1;
        block.Inlines.Add(new Run(text[..cut]));
        var tail = new StackPanel { Orientation = Orientation.Horizontal };
        tail.Children.Add(new TextBlock
        {
            Text = text[cut..],
            FontFamily = Tokens.Mono,
            FontSize = Tokens.Get<double>("TextBody"),
            Foreground = Tokens.Brush(tone),
            VerticalAlignment = VerticalAlignment.Center,
        });
        var mark = Chip(chip);
        mark.Margin = new Thickness(8, 0, 0, 0);
        tail.Children.Add(mark);
        block.Inlines.Add(new InlineUIContainer(tail) { BaselineAlignment = BaselineAlignment.Center });
        return block;
    }

    /// A piece of a line in its own tone, such as the number of a place.
    public static Run Span(string text, string tone) => new(text) { Foreground = Tokens.Brush(tone) };

    /// The tick of a done card before its title: the check of the set, small, in Positive.
    public static Inline Tick()
    {
        var check = Glyph.Draw("check", GlyphSize.Small, "Positive");
        check.Margin = new Thickness(0, 0, 6, 0);
        return new InlineUIContainer(check) { BaselineAlignment = BaselineAlignment.Center };
    }

    /// The blocker mark (D-486): the road barrier and a word, in the colour of waiting.
    public static FrameworkElement BlockerMark(string word)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Barrier());
        row.Children.Add(Mono(word, "Caution"));
        return row;
    }

    /// The road barrier of a blocker in the colour of waiting, 4 before what follows it.
    public static GlyphMark Barrier()
    {
        var barrier = Glyph.Draw("road-barrier", GlyphSize.Small, "Caution");
        barrier.Margin = new Thickness(0, 0, 4, 0);
        return barrier;
    }

    /// The type of a card under its title: nothing for a task, a quiet word for a debt or an idea,
    /// the blocker mark for a blocker.
    public static FrameworkElement? TypeTag(CardType type) => type switch
    {
        CardType.Task => null,
        CardType.Blocker => BlockerMark(Strings.OfficeTypeBlocker),
        _ => Mono(TypeWord(type), "QuietText"),
    };

    public static string ColumnName(CardStatus status) => status switch
    {
        CardStatus.Backlog => Strings.OfficeColumnBacklog,
        CardStatus.Todo => Strings.OfficeColumnTodo,
        _ => Strings.OfficeColumnDone,
    };

    /// The status as the value of a chip and a row of its list: lower case.
    public static string StatusWord(CardStatus status) => status switch
    {
        CardStatus.Backlog => Strings.OfficeStatusBacklog,
        CardStatus.Todo => Strings.OfficeStatusTodo,
        _ => Strings.OfficeStatusDone,
    };

    public static string TypeWord(CardType type) => type switch
    {
        CardType.Debt => Strings.OfficeTypeDebt,
        CardType.Idea => Strings.OfficeTypeIdea,
        CardType.Blocker => Strings.OfficeTypeBlocker,
        _ => Strings.OfficeTypeTask,
    };

    public static string FocusWord(FocusList? list) => list switch
    {
        FocusList.Today => Strings.OfficeFocusToday,
        FocusList.Tomorrow => Strings.OfficeFocusTomorrow,
        FocusList.Week => Strings.OfficeFocusWeek,
        _ => Strings.OfficeFocusNone,
    };

    public static string RepeatWord(CardRepeat repeat) => repeat switch
    {
        CardRepeat.Daily => Strings.OfficeRepeatDaily,
        CardRepeat.Weekly => Strings.OfficeRepeatWeekly,
        _ => Strings.OfficeRepeatNone,
    };

    /// Why a change was refused, in words, or null when the window has nothing to say about it.
    /// goal says the words of an area: a goal is reached, not shipped.
    public static string? Refusal(OfficeResult result, bool goal = false) => result.Refusal switch
    {
        OfficeRefusal.OpenChecklist => string.Format(Culture, Strings.OfficeDoneRefused, result.Count),
        OfficeRefusal.OpenCriteria => string.Format(Culture, goal ? Strings.OfficeReachRefused : Strings.OfficeShipRefused, result.Count),
        OfficeRefusal.Busy => Strings.OfficeBusy,
        _ => null,
    };

    /// The same words for a change made through the store: a refusal Busy says what the store
    /// learned about the files (a spoiled file, a write that stopped halfway), not only "busy".
    public static string? Refusal(OfficeStore store, OfficeResult result, bool goal = false) =>
        result.Refusal == OfficeRefusal.Busy ? store.Trouble ?? Strings.OfficeBusy : Refusal(result, goal);

    public static string? Refusal(OfficeStore store, OfficeBookResult result) =>
        result.Refusal == OfficeRefusal.Busy ? store.Trouble ?? Strings.OfficeBusy : null;

    /// When a thing happened: "today, 19:22", "yesterday, 19:22" or "23 November, 19:22".
    public static string When(DateTimeOffset at, DateTimeOffset now)
    {
        var local = at.ToLocalTime();
        var time = local.ToString("t", Culture);
        var days = DateOnly.FromDateTime(now.ToLocalTime().Date).DayNumber - DateOnly.FromDateTime(local.Date).DayNumber;
        return days switch
        {
            <= 0 => string.Format(Culture, Strings.OfficeTodayAt, time),
            1 => string.Format(Culture, Strings.OfficeYesterday, time),
            _ => local.ToString(Strings.Language == StringLanguage.Russian ? "d MMMM" : "MMMM d", Culture) + ", " + time,
        };
    }

    /// "48 карточек", "1 card".
    public static string Cards(int count) => string.Format(Form(count) switch
    {
        CountForm.One => Strings.OfficeCardsOne,
        CountForm.Few => Strings.OfficeCardsFew,
        _ => Strings.OfficeCardsMany,
    }, count);

    /// Month names and dates follow the language of the window, not of Windows: "ноябрь 2026".
    public static CultureInfo Culture => LanguageChoice.Words;

    /// The Russian forms count by the last digits (21 карточка); English has "one" only for 1.
    private static CountForm Form(int count) =>
        Strings.Language == StringLanguage.Russian ? CountForms.Of(count) : count == 1 ? CountForm.One : CountForm.Many;


    /// Lays out a text and its chip: the chip takes its width first, the text gets the rest.
    private sealed class ChipRow : Panel
    {
        private const double Gap = 8;

        protected override Size MeasureOverride(Size availableSize)
        {
            var chip = Children[1];
            chip.Measure(availableSize);
            var room = Math.Max(0, availableSize.Width - chip.DesiredSize.Width - Gap);
            Children[0].Measure(new Size(room, availableSize.Height));
            return new Size(
                Children[0].DesiredSize.Width + Gap + chip.DesiredSize.Width,
                Math.Max(Children[0].DesiredSize.Height, chip.DesiredSize.Height));
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var text = Children[0];
            var chip = Children[1];
            var textWidth = Math.Min(text.DesiredSize.Width, Math.Max(0, finalSize.Width - chip.DesiredSize.Width - Gap));
            text.Arrange(new Rect(0, (finalSize.Height - text.DesiredSize.Height) / 2, textWidth, text.DesiredSize.Height));
            chip.Arrange(new Rect(textWidth + Gap, (finalSize.Height - chip.DesiredSize.Height) / 2, chip.DesiredSize.Width, chip.DesiredSize.Height));
            return finalSize;
        }
    }

    /// "Moved from October" in caution: a promise from a month that is over, or a release the owner
    /// moved. The tip holds every move.
    public static FrameworkElement? Moved(OfficeRelease release, DateOnly today)
    {
        var from = OfficeReleases.IsOverdue(release, today) ? release.Month : release.Moves.LastOrDefault()?.From;
        if (from is null)
        {
            return null;
        }

        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        var mark = Glyph.Draw("pending", GlyphSize.Small, "Caution");
        mark.Margin = new Thickness(0, 0, 5, 0);
        line.Children.Add(mark);
        line.Children.Add(Mono(string.Format(OfficeLook.Culture, Strings.OfficeMovedFrom, MonthName(from, genitive: true)), "Caution"));
        if (release.Moves.Count > 0)
        {
            line.ToolTip = string.Join("\n", release.Moves.Select(move => move.To is { } to
                ? string.Format(OfficeLook.Culture, Strings.OfficeMove, MonthName(move.From, genitive: true), MonthName(to, genitive: false), move.On.ToDateTime(TimeOnly.MinValue))
                : string.Format(OfficeLook.Culture, Strings.OfficeMoveLater, MonthName(move.From, genitive: true), move.On.ToDateTime(TimeOnly.MinValue))));
        }

        return line;
    }

    /// The name of a month of the roadmap ("2026-10"): "октября" after "с", "ноябрь" after "на".
    public static string MonthName(string month, bool genitive)
    {
        if (!DateOnly.TryParseExact(month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return month;
        }

        var names = OfficeLook.Culture.DateTimeFormat;
        return (genitive ? names.MonthGenitiveNames : names.MonthNames)[date.Month - 1];
    }
}
