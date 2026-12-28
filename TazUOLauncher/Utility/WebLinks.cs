using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace TazUOLauncher;

internal static class WebLinks
{
    /// <summary>Shows a folder in the system's file manager.</summary>
    public static void OpenFolder(string folder)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
            else // Given as its own argument, since the path can have spaces.
                Process.Start(new ProcessStartInfo(RuntimeInformation.IsOSPlatform(OSPlatform.OSX) ? "open" : "xdg-open") { ArgumentList = { folder } });
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to open the folder: {ex.Message}");
        }
    }

    public static void OpenURLInBrowser(string url)
    {
        try
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            {
                Process.Start("xdg-open", url);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                Process.Start("open", url);
            }
            else
            {
                throw new PlatformNotSupportedException("Unsupported operating system.");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to open URL: {ex.Message}");
        }
    }
}