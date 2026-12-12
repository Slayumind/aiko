/// «3 из 5», "3 of 5": how much of a list is done, in one form on every screen (D-609). The twin of
/// ProgressWords.cs.
public enum ProgressWords {
    public static func of(_ done: Int, _ all: Int) -> String {
        Strings.format(Strings.officeOf, done, all)
    }

    public static func of<T>(_ items: [T], _ done: (T) -> Bool) -> String {
        of(items.filter(done).count, items.count)
    }

    /// «отмечено 3 из 5», "3 of 5 ticked": the criteria of a release.
    public static func ticked<T>(_ items: [T], _ done: (T) -> Bool) -> String {
        Strings.format(Strings.officeTickedOf, items.filter(done).count, items.count)
    }
}
