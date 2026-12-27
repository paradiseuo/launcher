using System;
using System.IO;
using System.Reflection;

namespace TazUOLauncher;

/// <summary>
/// Keeps a shortcut with the launcher's icon in the launcher's folder on Linux, where a program file can't carry an icon
/// of its own. It holds full paths, so it's written on start instead of being part of the download.
/// </summary>
internal static class LinuxShortcut
{
    private const string ICON_RESOURCE = "TazUOLauncher.Resources.icon.png";
    private const string SHORTCUT_FILE = "ParadiseUO.desktop";
    private const string ICON_FILE = "icon.png";

    private static string IconPath => Path.Combine(PathHelper.SettingsPath, ICON_FILE);

    /// <summary>Writes the shortcut, unless it's there already and points to the right place.</summary>
    public static void Refresh()
    {
        if (!PlatformHelper.IsLinux || !Updater.IsPacked)
            return;

        try
        {
            string shortcut = Path.Combine(PathHelper.LauncherPath, SHORTCUT_FILE);
            string entry = BuildEntry(Path.GetFullPath(Environment.ProcessPath!), IconPath);

            if (File.Exists(IconPath) && File.Exists(shortcut) && File.ReadAllText(shortcut) == entry)
                return;

            WriteIcon(IconPath);
            WriteEntry(shortcut, entry);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
        }
    }

    /// <summary>Writes out the text of the shortcut.</summary>
    /// <param name="launcher">The full path of the launcher.</param>
    /// <param name="icon">The full path of its icon.</param>
    internal static string BuildEntry(string launcher, string icon) => string.Join('\n',
        "[Desktop Entry]",
        "Type=Application",
        "Name=ParadiseUO",
        "Comment=Play Paradise",
        $"Exec={QuoteProgram(launcher)}",
        $"Icon={icon.Replace("\\", "\\\\")}",
        "Terminal=false",
        "Categories=Game;",
        "StartupWMClass=ParadiseUOLauncher",
        string.Empty);

    /// <summary>
    /// Quotes a path for the Exec line. The path is escaped twice, once for the quotes and once for the file, and a
    /// percent sign is doubled, since a single one stands for a file to open.
    /// </summary>
    private static string QuoteProgram(string path)
    {
        string quoted = path.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("`", "\\`").Replace("$", "\\$");

        return $"\"{quoted.Replace("\\", "\\\\").Replace("%", "%%")}\"";
    }

    private static void WriteIcon(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);

        using Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream(ICON_RESOURCE)!;
        using FileStream target = File.Create(path);
        source.CopyTo(target);
    }

    private static void WriteEntry(string path, string entry)
    {
        File.WriteAllText(path, entry);

        // Desktops ask before opening a shortcut that isn't marked as a program.
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
    }
}
