namespace Aiko.Core;

/// Whether two folders are one, and whether a folder holds a path, as every part of Aiko compares
/// them: the slashes of both systems, no slash at the end, letters of either case (the disks of
/// Windows and of a Mac do not tell them apart). Five parts compared folders each in their own way.
///
///     FolderPaths.Same(@"C:\Work\", "c:/work")          // true
///     FolderPaths.Contains(@"D:\work", @"D:\work\app")  // true; not D:\workshop
public static class FolderPaths
{
    /// "C:\Work\" becomes "C:/Work": one slash, none at the end.
    public static string Normal(string folder) => folder.Trim().Replace('\\', '/').TrimEnd('/');

    public static bool Same(string a, string b) =>
        string.Equals(Normal(a), Normal(b), StringComparison.OrdinalIgnoreCase);

    /// The folder itself or anything inside it.
    public static bool Contains(string folder, string path)
    {
        if (folder.Trim().Length == 0)
        {
            return false;
        }

        var root = Normal(folder);
        var inside = Normal(path);
        return inside.Equals(root, StringComparison.OrdinalIgnoreCase)
            || inside.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase);
    }

    /// Inside the folder, and not the folder itself.
    public static bool Below(string folder, string path) => Contains(folder, path) && !Same(folder, path);
}
