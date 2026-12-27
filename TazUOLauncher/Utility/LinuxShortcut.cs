using System;
using System.IO;
using System.Reflection;

namespace TazUOLauncher;

/// <summary>
/// Puts the launcher on the desktop and in the application menu on Linux. A program file can't carry an icon of its own
/// there, so a plain link to it never shows one.
/// </summary>
internal static class LinuxShortcut
{
    private const string ICON_RESOURCE = "TazUOLauncher.Resources.icon.png";
    private const string FILE_NAME = "paradiseuo.desktop";

    /// <summary>Makes both shortcuts, replacing any it made before.</summary>
    /// <returns>False when they couldn't be written.</returns>
    public static bool TryCreate()
    {
        try
        {
            string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create);
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string icon = Path.Combine(data, "icons", "hicolor", "256x256", "apps", "paradiseuo.png");
            string entry = BuildEntry(Path.GetFullPath(Environment.ProcessPath!), icon);

            WriteIcon(icon);
            WriteEntry(Path.Combine(data, "applications"), entry);

            if (Directory.Exists(desktop))
                WriteEntry(desktop, entry);

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to create the shortcut: {ex.Message}");
            return false;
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

    private static void WriteEntry(string folder, string entry)
    {
        string path = Path.Combine(folder, FILE_NAME);

        Directory.CreateDirectory(folder);
        File.WriteAllText(path, entry);

        // Desktops ask before opening a shortcut that isn't marked as a program.
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
    }
}
