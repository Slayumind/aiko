using Aiko.Core.Series;
using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// The words of the keys line of the sessions, the question of a close and the time of a row
/// (D-557, D-558). Which pairs stand where is in spec/cases/terminal-window.
public class SessionKeysTests
{
    [Fact]
    public void Ctrl_B_says_what_it_will_do_with_the_list()
    {
        Assert.Equal(Strings.KeysFold, SessionKeys.For(ListMode.Browse, hasSession: true, folded: false)[0].Pair.Verb);
        Assert.Equal(Strings.KeysUnfold, SessionKeys.For(ListMode.Browse, hasSession: true, folded: true)[0].Pair.Verb);
    }

    [Fact]
    public void Close_is_red_always_and_its_answer_is_held()
    {
        var close = SessionKeys.For(ListMode.Browse, hasSession: true, folded: false).Single(key => key.Action == SessionKeyAction.Close);
        Assert.Equal(KeyTone.Danger, close.Pair.Tone);
        Assert.False(close.Pair.Holds);

        var answer = SessionKeys.For(ListMode.Closing, hasSession: true, folded: false)[0];
        Assert.Equal(KeyPairs.HoldToClose, answer.Pair);
        Assert.True(answer.Pair.Holds);
    }

    [Fact]
    public void A_working_session_asks_to_stop_and_close()
    {
        Assert.Equal(Strings.TerminalStopAndCloseAsk, SessionRows.CloseQuestion(RowState.Working));
        Assert.Equal(Strings.TerminalCloseAsk, SessionRows.CloseQuestion(RowState.Waiting));
        Assert.Equal(Strings.TerminalCloseAsk, SessionRows.CloseQuestion(RowState.Done));
        Assert.Equal(Strings.TerminalCloseAsk, SessionRows.CloseQuestion(RowState.Asleep));
        Assert.Equal(Strings.TerminalCloseAsk, SessionRows.CloseQuestion(RowState.Stopped));
    }

    [Fact]
    public void The_time_of_a_row_is_in_the_words_of_its_unit()
    {
        Assert.Equal(Strings.SpanUnderMinute, SessionRows.TimeText(new WaitTime(WaitUnit.UnderMinute, 0)));
        Assert.Equal(string.Format(System.Globalization.CultureInfo.InvariantCulture, Strings.SpanHours, 4), SessionRows.TimeText(new WaitTime(WaitUnit.Hours, 4)));
        Assert.Equal(string.Format(System.Globalization.CultureInfo.InvariantCulture, Strings.SpanDays, 2), SessionRows.TimeText(new WaitTime(WaitUnit.Days, 2)));
    }

    [Fact]
    public void A_row_waits_since_its_terminal_came_to_it_and_sleeps_since_it_was_used()
    {
        var sessions = TerminalSessions.Empty
            .Add("a", "Aiko", "/work", "asks", 100)
            .Add("b", "Aiko", "/work", "sleeps", 200);
        var rows = SessionRows.For(sessions, "Aiko", id => id == "a" ? new LiveTerminal(TerminalActivity.Waiting, "") { Since = 150, Asks = true } : null)
            .Single().Rows;

        Assert.Equal((150L, true, StateSign.Question), (rows[0].Since, rows[0].Asks, SessionRows.Sign(rows[0])));
        Assert.Equal((200L, false, StateSign.Asleep), (rows[1].Since, rows[1].Asks, SessionRows.Sign(rows[1])));
    }
}
