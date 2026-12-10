using Aiko.Core.Office;

namespace Aiko.Core.Tests.Office;

public class CardOrderTests
{
    [Fact]
    public void Cards_go_by_the_row_then_the_owner_order_then_the_number()
    {
        OfficeCard[] cards =
        [
            new() { Created = DateTimeOffset.UnixEpoch, Number = 5, Title = "later", When = Horizon.Later },
            new() { Created = DateTimeOffset.UnixEpoch, Number = 3, Title = "today second", When = Horizon.Today, Order = 2 },
            new() { Created = DateTimeOffset.UnixEpoch, Number = 9, Title = "today first", When = Horizon.Today, Order = 1 },
            new() { Created = DateTimeOffset.UnixEpoch, Number = 1, Title = "today first too", When = Horizon.Today, Order = 1 },
        ];
        Assert.Equal([1, 9, 3, 5], cards.InRow().Select(c => c.Number));
    }

    /// The window and the tools sort cards through CardOrder only.
    [Fact]
    public void Cards_are_sorted_in_one_place()
    {
        var src = Path.Combine(SpecCases.Repository(), "src");
        var found = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => Path.GetFileName(path) != "CardOrder.cs")
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path), @"\.ThenBy\(c => c\.Order\)\s*\.ThenBy\(c => c\.Number\)"))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(found.Count == 0, string.Join(", ", found));
    }
}