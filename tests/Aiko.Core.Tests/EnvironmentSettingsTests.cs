namespace Aiko.Core.Tests;

public class EnvironmentSettingsTests
{
    private const string TwoEnvironments = """
        {
          "ringEnvironment": "Personal",
          "environments": [
            { "name": "Personal", "configDirectories": ["C:\\Users\\slayu\\.claude-personal"], "directMode": false },
            { "name": "Work", "configDirectories": ["C:\\Users\\slayu\\.claude"], "directMode": true }
          ]
        }
        """;

    [Fact]
    public void Reads_environments_with_their_folders_and_direct_mode()
    {
        var settings = EnvironmentSettings.FromJson(TwoEnvironments);

        Assert.Equal(2, settings.Environments.Count);
        Assert.Equal("Personal", settings.Environments[0].Name);
        Assert.False(settings.Environments[0].DirectMode);
        Assert.True(settings.Environments[1].DirectMode);
        Assert.Equal(@"C:\Users\slayu\.claude", settings.Environments[1].ConfigDirectories.Single());
    }

    /// Older versions kept the environment of the ring in the file. The rings are gone (D-673), and so is the
    /// field after the next save.
    [Fact]
    public void The_environment_of_the_ring_in_an_older_file_is_left_out()
    {
        Assert.DoesNotContain("ring", EnvironmentSettings.FromJson(TwoEnvironments).ToJson(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Environments_without_a_name_or_a_folder_are_dropped()
    {
        var settings = EnvironmentSettings.FromJson("""
            {
              "environments": [
                { "name": "", "configDirectories": ["C:\\x"] },
                { "name": "No folders", "configDirectories": [] },
                { "name": "Good", "configDirectories": ["C:\\x"] }
              ]
            }
            """);

        Assert.Single(settings.Environments);
        Assert.Equal("Good", settings.Environments[0].Name);
    }

    [Fact]
    public void What_is_written_can_be_read_back()
    {
        var settings = EnvironmentSettings.FromJson(TwoEnvironments);

        var again = EnvironmentSettings.FromJson(settings.ToJson());

        Assert.Equal(2, again.Environments.Count);
        Assert.True(again.Environments.Single(e => e.Name == "Work").DirectMode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{}")]
    [InlineData("{ \"environments\": [] }")]
    public void Anything_unusable_means_no_environments_yet(string json)
    {
        var settings = EnvironmentSettings.FromJson(json);

        Assert.False(settings.HasEnvironments);
    }

    [Fact]
    public void A_file_from_before_the_persona_reads_with_the_persona_off()
    {
        var settings = EnvironmentSettings.FromJson(TwoEnvironments);

        Assert.All(settings.Environments, e => Assert.False(e.Persona));
    }

    [Fact]
    public void The_persona_flag_survives_a_trip_through_the_file()
    {
        var settings = EnvironmentSettings.FromJson(TwoEnvironments);
        var withPersona = settings with
        {
            Environments = [settings.Environments[0] with { Persona = true }, settings.Environments[1]],
        };

        var json = withPersona.ToJson();
        var back = EnvironmentSettings.FromJson(json);

        Assert.True(back.Environments[0].Persona);
        Assert.False(back.Environments[1].Persona);
        Assert.Contains($"\"schemaVersion\": {EnvironmentSettings.CurrentSchema}", json);
    }
}
