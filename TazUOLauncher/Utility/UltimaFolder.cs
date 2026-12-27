using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace TazUOLauncher;

/// <summary>How far along an Ultima Online folder is.</summary>
internal enum UltimaState
{
    Missing,

    /// <summary>Installed, but its patcher hasn't finished.</summary>
    Unpatched,
    Ready
}

/// <summary>Finds and checks the folder holding the official game files.</summary>
internal static class UltimaFolder
{
    private const string CLIENT_FILE = "client.exe";
    private const int CHILD_DEPTH = 4;
    private const int SISTER_DEPTH = 3;
    private const int MAX_FOLDERS = 1500;
    private const long MEGABYTE = 1024 * 1024;

    /// <summary>How long the files must go unchanged before the patcher counts as finished.</summary>
    private static readonly TimeSpan settleTime = TimeSpan.FromSeconds(30);

    /// <summary>Files from the whole of the patch, each with a size well under its finished one.</summary>
    private static readonly (string Name, long MinimumSize)[] patchedFiles =
    [
        (CLIENT_FILE, 1),
        ("tiledata.mul", MEGABYTE),
        ("hues.mul", 1),
        ("cliloc.enu", MEGABYTE),
        ("anim.mul", 100 * MEGABYTE),
        ("artLegacyMUL.uop", 80 * MEGABYTE),
        ("gumpartLegacyMUL.uop", 40 * MEGABYTE),
        ("soundLegacyMUL.uop", 80 * MEGABYTE),
        ("map0LegacyMUL.uop", 40 * MEGABYTE),
        ("statics0.mul", 10 * MEGABYTE)
    ];

    /// <summary>Checks a folder's files.</summary>
    /// <param name="folder">The folder to check.</param>
    /// <param name="mustBeSettled">Whether files still being written count as unpatched. False for a folder in use.</param>
    public static UltimaState Check(string? folder, bool mustBeSettled = false)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            return UltimaState.Missing;

        try
        {
            // Linux tells Cliloc.enu and cliloc.enu apart, and an install can hold both.
            ILookup<string, FileInfo> files = new DirectoryInfo(folder).EnumerateFiles()
                .ToLookup(file => file.Name, StringComparer.OrdinalIgnoreCase);

            if (!files.Contains(CLIENT_FILE))
                return UltimaState.Missing;

            foreach ((string name, long minimumSize) in patchedFiles)
            {
                if (!files[name].Any(file => file.Length >= minimumSize))
                    return UltimaState.Unpatched;

                if (mustBeSettled && files[name].Any(file => DateTime.UtcNow - file.LastWriteTimeUtc < settleTime
                                                             && file.LastWriteTimeUtc <= DateTime.UtcNow))
                    return UltimaState.Unpatched;
            }

            return UltimaState.Ready;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
            return UltimaState.Missing;
        }
    }

    /// <summary>Whether the client could run at all from a folder, for a player who says it's finished anyway.</summary>
    public static bool IsUsable(string? folder) =>
        Check(folder) == UltimaState.Ready || (Check(folder) == UltimaState.Unpatched && HasFile(folder!, "tiledata.mul"));

    /// <summary>
    /// Looks inside the launcher's folder and the ones beside it, and in any folder an older launcher used. Never
    /// farther, so it doesn't crawl the whole computer.
    /// </summary>
    /// <returns>The best folder found and its state.</returns>
    public static (string? Folder, UltimaState State) Find(IEnumerable<string> alsoTry)
    {
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(PathHelper.DataPath));
        string? parent = Path.GetDirectoryName(root);
        (string? Folder, UltimaState State) best = (null, UltimaState.Missing);

        IEnumerable<string> candidates = alsoTry.Concat(Walk(root, CHILD_DEPTH, null));

        if (parent != null)
            candidates = candidates.Concat(Walk(parent, SISTER_DEPTH, root));

        foreach (string folder in candidates)
        {
            UltimaState state = Check(folder, true);

            if (state > best.State)
                best = (folder, state);

            if (state == UltimaState.Ready)
                break;
        }

        return best;
    }

    private static bool HasFile(string folder, string name) =>
        Directory.EnumerateFiles(folder).Any(file => string.Equals(Path.GetFileName(file), name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Lists folders level by level, nearest first, up to a depth and a total.</summary>
    private static IEnumerable<string> Walk(string start, int depth, string? skip)
    {
        var queue = new Queue<(string Folder, int Depth)>();
        queue.Enqueue((start, 0));

        for (int seen = 0; seen < MAX_FOLDERS && queue.TryDequeue(out var next); seen++)
        {
            yield return next.Folder;

            if (next.Depth == depth)
                continue;

            foreach (string child in Children(next.Folder))
            {
                bool ownFolder = child == PathHelper.ClientPath || child == PathHelper.SettingsPath;

                if (child != skip && !ownFolder && !Path.GetFileName(child).StartsWith('.'))
                    queue.Enqueue((child, next.Depth + 1));
            }
        }
    }

    private static string[] Children(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).GetDirectories()
                .Where(child => (child.Attributes & FileAttributes.ReparsePoint) == 0)
                .Select(child => child.FullName)
                .ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
