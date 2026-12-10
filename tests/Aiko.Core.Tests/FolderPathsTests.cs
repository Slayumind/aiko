namespace Aiko.Core.Tests;

public class FolderPathsTests
{
    [Theory]
    [InlineData(@"C:\Work\", "c:/work", true)]
    [InlineData("/Users/me/aiko/", "/users/me/aiko", true)]
    [InlineData(@"C:\Work", @"C:\Workshop", false)]
    public void Two_ways_to_write_one_folder_are_the_same(string a, string b, bool same) =>
        Assert.Equal(same, FolderPaths.Same(a, b));

    [Theory]
    [InlineData(@"D:\work", @"D:\work", true, false)]
    [InlineData(@"D:\work", @"D:\work\app", true, true)]
    [InlineData(@"D:\work\", "d:/WORK/app/src", true, true)]
    [InlineData(@"D:\work", @"D:\workshop", false, false)]
    [InlineData("", @"D:\work", false, false)]
    public void A_folder_holds_itself_and_what_is_inside(string folder, string path, bool contains, bool below)
    {
        Assert.Equal(contains, FolderPaths.Contains(folder, path));
        Assert.Equal(below, FolderPaths.Below(folder, path));
    }

    /// Folders are compared in one place: five parts had their own rules for slashes and case.
    [Fact]
    public void Folders_are_compared_in_one_place()
    {
        var src = Path.Combine(SpecCases.Repository(), "src");
        var found = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            .Where(path => Path.GetFileName(path) != "FolderPaths.cs")
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(path),
                @"StartsWith\(\w+(\.\w+)? \+ (""/""|Path\.DirectorySeparatorChar)|TrimEndingDirectorySeparator\(\w+\), Path\.TrimEndingDirectorySeparator"))
            .Select(Path.GetFileName)
            .ToList();
        Assert.True(found.Count == 0, string.Join(", ", found));
    }
}