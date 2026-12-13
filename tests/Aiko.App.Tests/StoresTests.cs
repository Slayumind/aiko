using System.IO;
using Aiko.Core;

namespace Aiko.App.Tests;

public sealed class StoresTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void Settings_environments_and_memory_are_written_into_the_home_of_the_test()
    {
        SettingsStore.Save(new AppSettings { Language = AikoLanguage.English });
        SettingsStore.SaveEnvironments(new EnvironmentSettings([new AikoEnvironment("Main", [Path.Combine(_home.Root, ".claude")])]));
        SettingsStore.SavePersona(PersonaSettings.FromJson(""));
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.Work, "Short answers first", "", new DateOnly(2026, 12, 13)));

        Assert.Equal(AikoLanguage.English, SettingsStore.Load().Language);
        Assert.Equal("Main", Assert.Single(SettingsStore.LoadEnvironments().Environments).Name);
        Assert.Equal("Short answers first", Assert.Single(MemoryStore.Load().Facts).Text);
        foreach (var name in new[] { "settings.json", "environments.json", "persona.json", "memory.json" })
        {
            Assert.Contains(_home.Files(), file => file.EndsWith(Path.Combine("Aiko", name), StringComparison.Ordinal));
        }
    }

    [Fact]
    public void A_second_home_starts_empty()
    {
        MemoryStore.Change(memory => MemoryHand.Add(memory, MemoryCategory.You, "Paints", "", new DateOnly(2026, 12, 13)));
        using var other = new TestHome();

        Assert.Empty(MemoryStore.Load().Facts);
        Assert.Empty(SettingsStore.LoadEnvironments().Environments);
    }

    [Fact]
    public void The_log_goes_into_the_home_of_the_test()
    {
        Log.Write("a line");

        Assert.StartsWith(_home.Root, Log.FilePath, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("a line", File.ReadAllText(Log.FilePath), StringComparison.Ordinal);
    }
}
