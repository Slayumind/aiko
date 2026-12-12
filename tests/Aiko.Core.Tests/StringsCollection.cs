namespace Aiko.Core.Tests;

/// The language of the words is one value for the whole process. Every test that changes it runs
/// in this collection, one at a time and after the parallel ones, and changes it only through
/// TestLanguage.Speak. LanguageGuardTests checks both rules over the test sources.
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class StringsCollection
{
    public const string Name = "The language of the words";
}

public static class TestLanguage
{
    /// Speaks this language until the result is disposed, then the language before it.
    public static IDisposable Speak(StringLanguage language)
    {
        var before = Strings.Language;
        Strings.Language = language;
        return new Restore(() => Strings.Language = before);
    }

    private sealed class Restore(Action undo) : IDisposable
    {
        public void Dispose() => undo();
    }
}
