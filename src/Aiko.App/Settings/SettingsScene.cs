using Aiko.Core;
using Aiko.Core.Terminal;

namespace Aiko.App;

/// What a snapshot asks the settings pages to draw (D-420). Only Aiko.Checks sets these; in Aiko they
/// stay empty, and the pages show the person's real state. They live apart from the pages, so a
/// check can set them before WPF has started.
static class SettingsScene
{
    /// The update line at this stage, with a made-up version and no request for its notes.
    internal static UpdateStage? Update { get; set; }

    /// The memory drawn from this file in place of the person's own, so a picture for the site never
    /// shows real facts. With it the memory block only draws: nothing is written.
    internal static string? MemoryFile { get; set; }

    /// The memory block open, editing, adding or erasing, so every state can be looked at.
    internal static string? MemoryState { get; set; }

    /// The voice page with this engine chosen, without saving it.
    internal static VoiceEngine? VoiceEngine { get; set; }

    /// The voice page with this model of the computer chosen, without saving it.
    internal static SpeechModel? SpeechModel { get; set; }

    /// The model of the local engine in this state; the file on the disk is not looked at.
    internal static ModelState? Model { get; set; }

    /// The stored key of OpenAI: this one, or none when it is empty. The real one is not read.
    internal static string? Key { get; set; }

    /// The account of every agent beside Claude Code at this stage; no program is asked.
    internal static AccountStage? AgentStage { get; set; }

    /// The environments drawn from this file in place of the person's own, with their Office
    /// folders, so a picture of the Office settings never reads or changes the real list. With it
    /// a change of the environments stays in memory: nothing is saved.
    internal static string? EnvironmentsFile { get; set; }
}

/// The model of the local engine as the page shows it: here, coming, or not come, with the bytes that
/// are here, and whether the program that reads it starts on this computer.
readonly record struct ModelState(bool Ready, bool Running, bool Failed, long Done, bool Starts = true);
