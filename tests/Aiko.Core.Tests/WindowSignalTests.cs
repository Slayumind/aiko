using Aiko.Core.Terminal;

namespace Aiko.Core.Tests;

/// Which state colours the terminal window. Cases: spec/cases/window-signal.
public class WindowSignalTests
{
    [Fact]
    public void Every_case_gives_the_same_signal()
    {
        foreach (var row in SpecCases.Json("window-signal").GetProperty("signals").EnumerateArray())
        {
            var sessions = row.GetProperty("sessions").EnumerateArray()
                .Select(state => Enum.Parse<RowState>(state.GetString()!, ignoreCase: true));

            Assert.Equal(
                Enum.Parse<WindowSignal>(row.GetProperty("signal").GetString()!, ignoreCase: true),
                WindowSignals.Of(sessions));
        }
    }

    [Fact]
    public void Every_case_finds_the_same_step_of_the_limit()
    {
        foreach (var row in SpecCases.Json("window-signal").GetProperty("steps").EnumerateArray())
        {
            var tone = Enum.Parse<LimitTone>(row.GetProperty("tone").GetString()!, ignoreCase: true);
            var step = Enum.Parse<LimitStep>(row.GetProperty("step").GetString()!, ignoreCase: true);
            Assert.True(
                step == WindowSignals.Step(tone, row.GetProperty("percent").GetInt32(), row.GetProperty("office").GetBoolean()),
                row.GetProperty("name").GetString());
        }
    }
}
