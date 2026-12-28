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

    /// "startWords": what the red strip of a session with no program says.
    [Fact]
    public void Each_reason_not_to_start_has_its_words()
    {
        using var _ = Speak(StringLanguage.English);
        foreach (var row in SpecCases.Json("terminal-window").GetProperty("startWords").EnumerateArray())
        {
            var problem = Enum.Parse<StartProblem>(row.GetProperty("problem").GetString()!, ignoreCase: true);
            var words = StartWords.Of(problem, row.GetProperty("shell").GetBoolean(), "/work/game", "Codex");

            Assert.Equal((row.GetProperty("title").GetString(), row.GetProperty("text").GetString()), (words.Title, words.Text));
        }

        Assert.Equal("Windows returned error 2. The log has the details.", StartWords.Of(StartProblem.Failed, false, "/work/game", "Codex", error: 2).Text);
    }

    /// A session that could not start is a problem in the list too: it does not sleep.
    [Fact]
    public void A_session_that_did_not_start_has_the_sign_of_a_stop()
    {
        using var _ = Speak(StringLanguage.English);
        var sessions = TerminalSessions.Empty.Add("a", "Aiko", "/work", "asks", 100);
        var row = SessionRows.For(sessions, "Aiko", id => LiveTerminal.NotStarted).Single().Rows.Single();

        Assert.Equal((StateSign.Stopped, "did not start"), (SessionRows.Sign(row), SessionRows.Says(row)));
        Assert.Equal(1, SessionRows.Counts(sessions, "Aiko", id => LiveTerminal.NotStarted).Stopped);
    }
}
