using System.Diagnostics;

namespace Aiko.App.Tests;

/// Nothing a test starts reaches the real accounts of the person: a test of the environment page once
/// moved the marketplace of the real Claude Code into its own folder, and the plugins were lost.
public sealed class TestHomeTests : IDisposable
{
    private readonly TestHome _home = new();

    public void Dispose() => _home.Dispose();

    [Fact]
    public void A_program_started_from_a_test_has_the_home_of_the_test()
    {
        using var program = Process.Start(new ProcessStartInfo("cmd.exe", "/d /c echo %USERPROFILE%")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;

        Assert.Equal(_home.Root, program.StandardOutput.ReadToEnd().Trim());
    }

    [Fact]
    public void A_test_finds_no_Claude_Code_to_start() => Assert.Null(ClaudeLauncher.FindClaude());
}
