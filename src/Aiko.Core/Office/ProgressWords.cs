using System.Globalization;

namespace Aiko.Core.Office;

/// «3 из 5», "3 of 5": how much of a list is done, in one form on every screen (D-609). Eight
/// places counted and formatted it each on their own, some with the culture of Windows.
public static class ProgressWords
{
    public static string Of(int done, int all) => string.Format(CultureInfo.InvariantCulture, Strings.OfficeOf, done, all);

    public static string Of<T>(IReadOnlyCollection<T> items, Func<T, bool> done) => Of(items.Count(done), items.Count);

    /// «отмечено 3 из 5», "3 of 5 ticked": the criteria of a release.
    public static string Ticked<T>(IReadOnlyCollection<T> items, Func<T, bool> done) =>
        string.Format(CultureInfo.InvariantCulture, Strings.OfficeTickedOf, items.Count(done), items.Count);
}
