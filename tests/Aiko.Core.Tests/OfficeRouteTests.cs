using System.Text.Json;
using Aiko.Core.Office;

namespace Aiko.Core.Tests;

/// Where a tool call of the Office works (D-563), by the rows of spec/cases/office-route.
public class OfficeRouteTests
{
    private static JsonElement Cases => SpecCases.Json("office-route");

    private static IReadOnlyList<OfficeRouteEnvironment> Environments =>
        [.. Cases.GetProperty("environments").EnumerateArray()
            .Select(environment => new OfficeRouteEnvironment(
                environment.GetProperty("name").GetString()!,
                [.. environment.GetProperty("decks").EnumerateArray().Select(deck => deck.GetString()!)])
            {
                Releases = [.. environment.GetProperty("releases").EnumerateArray().Select(number => number.GetInt32())],
                Cards = [.. environment.GetProperty("cards").EnumerateArray().Select(number => number.GetInt32())],
            })];

    [Fact]
    public void Every_call_works_in_the_environment_of_the_cases()
    {
        var here = Cases.GetProperty("here").GetString()!;
        foreach (var row in Cases.GetProperty("target").EnumerateArray())
        {
            var target = OfficeRoute.Target(row[0].GetString(), row[1], Environments, here);
            Assert.True(target == row[2].GetString(), $"{row.GetRawText()}: {target}");
        }
    }

    [Fact]
    public void A_number_in_more_than_one_environment_asks_for_one()
    {
        foreach (var row in Cases.GetProperty("choices").EnumerateArray())
        {
            var choices = OfficeRoute.Choices(row[0].GetString(), row[1], Environments, Cases.GetProperty("here").GetString()!);
            Assert.True(row[2].EnumerateArray().Select(name => name.GetString()).SequenceEqual(choices), $"{row.GetRawText()}: {string.Join(",", choices)}");
        }
    }

    [Fact]
    public void The_server_answers_a_number_of_two_environments_with_both_names()
    {
        var call = """{"jsonrpc":"2.0","id":7,"method":"tools/call","params":{"name":"office_release","arguments":{"release":64}}}""";
        var answer = JsonDocument.Parse(OfficeServer.AskWhere(call.Replace("64", "70", StringComparison.Ordinal), Environments, "Personal")!).RootElement.GetProperty("result");

        Assert.True(answer.GetProperty("isError").GetBoolean());
        Assert.Contains("Kodiaks, Studio", answer.GetProperty("content")[0].GetProperty("text").GetString());
        Assert.Null(OfficeServer.AskWhere(call, Environments, "Personal"));
    }

    [Fact]
    public void An_answer_from_another_environment_starts_with_its_name()
    {
        foreach (var row in Cases.GetProperty("labelled").EnumerateArray())
        {
            Assert.Equal(row[3].GetString(), OfficeRoute.Labelled(row[2].GetString()!, row[0].GetString()!, row[1].GetString()!));
        }
    }

    [Fact]
    public void Only_the_calls_of_the_cases_answer_from_every_environment()
    {
        foreach (var row in Cases.GetProperty("spans").EnumerateArray())
        {
            Assert.True(OfficeRoute.Spans(row[0].GetString(), row[1]) == row[2].GetBoolean(), row.GetRawText());
        }
    }

    [Fact]
    public void The_answers_of_every_environment_join_under_their_names()
    {
        var joined = Cases.GetProperty("joined");
        var answers = joined.GetProperty("answers").EnumerateArray()
            .Select(answer => (answer[0].GetString()!, answer[1].GetString()!, answer[2].GetBoolean()))
            .ToList();
        var (text, isError) = OfficeRoute.Join(answers);
        Assert.Equal(joined.GetProperty("text").GetString(), text);
        Assert.Equal(joined.GetProperty("isError").GetBoolean(), isError);
    }

    [Fact]
    public void Every_tool_but_those_of_the_session_may_name_its_environment()
    {
        foreach (var tool in OfficeToolList.All)
        {
            var names = tool.Properties.Select(property => property.Name).ToList();
            Assert.Equal(!OfficeRoute.Local.Contains(tool.Name), names.Contains(OfficeRoute.EnvironmentArgument));
        }
    }

    [Fact]
    public void A_spanning_call_answers_with_every_environment_and_changes_nothing()
    {
        var now = new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        var personal = new OfficeServerInput(new OfficeBook(OfficeData.Empty, OfficeArchive.Empty), now, "1.0.0", "Personal");
        var kodiaks = personal with { Environment = "Kodiaks" };
        var line = """{"jsonrpc":"2.0","id":7,"method":"tools/call","params":{"name":"office_decks","arguments":{}}}""";

        Assert.True(OfficeServer.Spans(line));
        var reply = OfficeServer.AnswerAcross(line, [personal, kodiaks]);

        Assert.NotNull(reply);
        Assert.Contains("Environment Personal:", reply);
        Assert.Contains("Environment Kodiaks:", reply);
    }
}
