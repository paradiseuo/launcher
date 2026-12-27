using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

namespace TazUOLauncher;

/// <summary>
/// The small program that replaces the launcher while it's closed. It's packed inside the launcher and written to a
/// temporary folder when needed.
/// </summary>
internal static class Updater
{
    private const string RESOURCE_NAME = "ParadiseUOUpdater";

    private static readonly Assembly assembly = typeof(Updater).Assembly;

    private static string FileName => RESOURCE_NAME + (PlatformHelper.IsWindows ? ".exe" : string.Empty);

    /// <summary>Whether this launcher carries its updater, which only a published one does.</summary>
    public static bool IsPacked => assembly.GetManifestResourceInfo(RESOURCE_NAME) != null;

    /// <summary>Whether the launcher can replace itself. A macOS app bundle must also be somewhere writable.</summary>
    public static bool CanUpdate => IsPacked && (!PathHelper.IsMacAppBundle || PathHelper.CanUpdateAppBundle());

    /// <summary>Starts the updater on a downloaded release. The launcher must close right after.</summary>
    /// <param name="zipPath">The downloaded release.</param>
    public static void Start(string zipPath)
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        string updater = Path.Combine(folder, FileName);

        using (Stream source = assembly.GetManifestResourceStream(RESOURCE_NAME)!)
        using (var target = new FileStream(updater, FileMode.CreateNew))
            source.CopyTo(target);

        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(updater, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        string launcher = PathHelper.AppBundlePath ?? Path.GetFullPath(Environment.ProcessPath!);
        string updateFolder = PathHelper.AppBundlePath == null
            ? PathHelper.LauncherPath
            : Directory.GetParent(PathHelper.AppBundlePath)!.FullName;

        // On Windows, ShellExecute starts the updater outside the launcher's job, so it outlives the launcher. Elsewhere
        // ShellExecute goes through xdg-open, which can't run a program.
        var start = new ProcessStartInfo(updater) { WorkingDirectory = folder, UseShellExecute = PlatformHelper.IsWindows };
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        start.ArgumentList.Add(Path.GetFullPath(zipPath));
        start.ArgumentList.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(updateFolder)));
        start.ArgumentList.Add(launcher);
        start.ArgumentList.Add(CONSTANTS.LAUNCHER_LATEST_URL);
        Process.Start(start);
    }
}
