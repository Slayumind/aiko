namespace Aiko.Core.Tests;

/// The places of the person come from ThisComputer alone, so a test or a check can put a home of its
/// own there and the real files stay as they are.
public class PlacesTests
{
    private static IEnumerable<string> App => SourceGuard.Files(SourceGuard.Folder("src", "Aiko.App"));

    [Fact]
    public void Nothing_in_the_app_asks_windows_for_the_folders_of_the_person() =>
        SourceGuard.NoneMatch(@"SpecialFolder\.(UserProfile|ApplicationData)\b", App);

    /// A place kept in a static field stays at the folder of the first use, whatever home comes after.
    [Fact]
    public void No_class_of_the_app_keeps_a_place_of_the_person() =>
        SourceGuard.NoneMatch(@"static readonly [^;]*?(ThisComputer\.(Folders|Home|Roaming)|[(= ](Home|Folder|Folders|Model)\b *[,+;.])[^;]*;", App, "WhisperNative.cs");
}
