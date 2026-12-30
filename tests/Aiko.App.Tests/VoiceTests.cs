using System.IO;
using System.Windows.Input;
using System.Windows.Threading;
using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App.Tests;

/// Voice input between the window, the session and the models of this computer.
[System.Runtime.Versioning.SupportedOSPlatform("windows10.0.17763")]
public class VoiceTests
{
    private const string Session = "5f0c8f5e-0000-4000-8000-000000000001";

    /// The names of files reach the recogniser from the hook of the session. Once the window gave an
    /// empty list here, and nothing noticed it for two months.
    [Fact]
    public void The_hint_hears_the_files_the_session_works_with()
    {
        using var home = new TestHome();
        Window.Run(() =>
        {
            var folder = Directory.CreateDirectory(Path.Combine(home.Root, "crawler")).FullName;
            var host = new TerminalHost(new EnvironmentSettings([new AikoEnvironment("Personal", [Path.Combine(home.Root, ".claude")])]), OneSession(folder), _ => null, keepsNothing: true);
            Assert.Equal(folder, host.VoiceContextNow()?.Folder);

            Event(new TerminalEvent(TerminalEventKind.Editing, "Lantern.cs", 1));
            Assert.True(Until(() => host.VoiceContextNow()?.Files.Contains("Lantern.cs") == true), "the hint does not know the file");

            var hint = VoiceHint.Build(folder, null, host.VoiceContextNow()!.Files);
            Assert.Equal("crawler, Lantern.cs.", hint);
        });
    }

    [Fact]
    public void Dictated_words_leave_a_mark_once_and_typed_words_none()
    {
        using var home = new TestHome();
        Window.Run(() =>
        {
            var goes = new List<string>();
            var editor = new TerminalEditor();
            editor.Show(new EditorSession(Session, SessionKind.Agent, home.Root, Path.DirectorySeparatorChar, home.Root));
            editor.DictatedGoes += () => goes.Add("mark");
            editor.Inserted += _ => goes.Add("words");

            // Straight into the line of the agent, with the editor away.
            Dictate(editor, "light the lantern");
            Assert.Equal(["mark", "words"], goes);

            // Into the open editor, and on with Enter.
            goes.Clear();
            editor.Compose();
            Dictate(editor, "open the door");
            Assert.Empty(goes);
            editor.Press(Key.Enter, ModifierKeys.None);
            Assert.Equal(["mark", "words"], goes);

            goes.Clear();
            editor.Compose();
            editor.TypeForCheck("typed by hand");
            editor.Press(Key.Enter, ModifierKeys.None);
            Assert.Equal(["words"], goes);

            // Dictated, wiped, then typed: nothing of the message was said aloud.
            goes.Clear();
            editor.Compose();
            Dictate(editor, "forget it");
            editor.ClearForCheck();
            editor.TypeForCheck("typed again");
            editor.Press(Key.Enter, ModifierKeys.None);
            Assert.Equal(["words"], goes);
        });
    }

    [Fact]
    public void The_mark_holds_the_time_and_goes_with_the_session()
    {
        using var home = new TestHome();
        DictatedMarks.Write(Session);
        var file = Path.Combine(ThisComputer.Folders.DictatedFolder, Session + ".json");
        Assert.Equal(DictatedMark.Context, DictatedMark.Said(File.ReadAllText(file), DateTimeOffset.Now));

        DictatedMarks.Forget(Session);
        Assert.False(File.Exists(file));
        DictatedMarks.Write("../outside");
        Assert.DoesNotContain(home.Files(), name => name.Contains("outside"));
    }

    /// The window holds every session: a broken model must end as "no recogniser", never as a crash.
    /// A one minute recording once came back with 49 of its 112 words, and with timestamps alone one
    /// phrase of it came back thirteen times (WhisperRecognizer.Settings says why).
    [Fact]
    public void Whisper_neither_loses_nor_repeats_the_words_of_a_long_recording()
    {
        Assert.True(WhisperNative.Ready);
        var settings = WhisperRecognizer.Settings(hintTokens: 14);

        Assert.Equal(0, settings.no_timestamps);
        Assert.Equal(1, settings.carry_initial_prompt);
        Assert.Equal(15, settings.n_max_text_ctx);
    }

    [Fact]
    public void A_broken_model_opens_no_recogniser()
    {
        using var home = new TestHome();
        var broken = Path.Combine(home.Root, VoiceModel.TinyAsr.FileName);
        Assert.True(LocalEngines.Ready(VoiceModel.TinyAsr), "aiko_tinyasr.dll is not next to the app");
        foreach (var bytes in new[] { new byte[0], new byte[200_000], Noise(200_000) })
        {
            File.WriteAllBytes(broken, bytes);
            Assert.Null(LocalEngines.Open(VoiceModel.TinyAsr, broken, "ru", "Lantern.cs."));
        }
    }

    /// Voice input works from the first press, with nothing downloaded: the default model lies next to the
    /// app, whole, and reads both languages of the setting.
    [Fact]
    public void The_default_model_is_next_to_the_app_and_opens()
    {
        using var home = new TestHome();
        Assert.True(VoiceModel.Default.Inside);
        Assert.Equal(VoiceModel.Default.Bytes, LocalEngines.BytesOf(VoiceModel.Default));
        foreach (var language in new[] { "ru", "en" })
        {
            using var recognizer = LocalEngines.Open(VoiceModel.Default, language, "Lantern.cs.");
            Assert.NotNull(recognizer);
            Assert.Equal("", recognizer.Read(DictationText.Empty, new float[16_000], last: true).Text);
        }
    }

    [Fact]
    public void A_recording_goes_to_the_log_as_numbers()
    {
        var meter = new VoiceMeter("tinyasr");
        meter.Finishing();
        meter.Look();
        Assert.Matches(@"^voice input: tinyasr, 2\.0 s of sound, text \d+\.\d\d s after the end, processor \d+\.\d s, memory \d+ MB$", meter.Line(32_000));
    }

    private static TerminalSessions OneSession(string folder) =>
        TerminalSessions.Empty.Add(Session, "Personal", folder, "crawler", DateTimeOffset.UtcNow.ToUnixTimeSeconds()).Opened(Session);

    /// Waits on the thread of the window: the events of a session come through its queue.
    private static bool Until(Func<bool> done)
    {
        var frame = new DispatcherFrame();
        var end = DateTime.UtcNow.AddSeconds(10);
        var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(20), DispatcherPriority.Background, (_, _) => frame.Continue = !done() && DateTime.UtcNow < end, Dispatcher.CurrentDispatcher);
        Dispatcher.PushFrame(frame);
        timer.Stop();
        return done();
    }

    private static byte[] Noise(int count)
    {
        var bytes = new byte[count];
        new Random(7).NextBytes(bytes);
        return bytes;
    }

    private static void Event(TerminalEvent happened)
    {
        Directory.CreateDirectory(ThisComputer.Folders.TerminalEventsFolder);
        File.WriteAllText(Path.Combine(ThisComputer.Folders.TerminalEventsFolder, Session + ".json"), happened.ToJson());
    }

    private static void Dictate(TerminalEditor editor, string words)
    {
        editor.BeginDictation();
        editor.EndDictation(words);
    }
}
