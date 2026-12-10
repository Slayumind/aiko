using Aiko.Core.Series;
using Aiko.Core.Terminal;
using static Aiko.Core.Tests.TestLanguage;

namespace Aiko.Core.Tests.Terminal;

/// spec/cases/terminal-window, "mainKeys": the pairs of a page in place of a terminal (D-609).
[Collection(StringsCollection.Name)]
public class MainKeysCaseTests
{
    [Fact]
    public void Each_page_in_place_of_a_terminal_has_its_pairs()
    {
        using var _ = Speak(StringLanguage.English);
        foreach (var row in SpecCases.Json("terminal-window").GetProperty("mainKeys").EnumerateArray())
        {
            IReadOnlyList<KeyPair> pairs = row.GetProperty("page").GetString() switch
            {
                "resume" => [MainKeys.Resume],
                "noClaude" => MainKeys.NotStarted(StartProblem.NoClaude),
                "failed" => MainKeys.NotStarted(StartProblem.Failed),
                "folderGone" => MainKeys.NotStarted(StartProblem.FolderGone),
                _ => MainKeys.Stop(StopQuestion.For(StopReason.Quit)),
            };
            var expected = row.GetProperty("pairs").EnumerateArray().Select(pair => (pair[0].GetString(), pair[1].GetString(), pair[2].GetString())).ToList();
            Assert.Equal(expected, pairs.Select(pair => ((string?)(pair.Holds ? "Space" : pair.Key), (string?)pair.Verb, (string?)pair.Tone.ToString())).ToList());
        }
    }
}
