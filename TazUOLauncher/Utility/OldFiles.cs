using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TazUOLauncher;

/// <summary>
/// Clears up after launchers that kept profiles and loose files in the launcher's folder. Old profiles are moved inside
/// <c>Settings</c> with their passwords removed, and give their settings to an account added with the same username.
/// </summary>
internal static class OldFiles
{
    private const string OLD_SETTINGS_FILE = "launcherdata.json";
    private const string PASSWORD = "password";

    private static readonly string[] looseFiles =
    [
        "ParadiseUOLauncher.pdb",
        "ParadiseUOUpdater*",
        "libHarfBuzzSharp.*",
        "libSkiaSharp.*",
        "av_libglesv2.dll"
    ];

    private static string OldProfiles => Path.Combine(PathHelper.DataPath, "Profiles");
    private static string KeptProfiles => Path.Combine(PathHelper.SettingsPath, "Old Profiles");

    private sealed record OldProfile(string ProfileFile, string SettingsFile, JsonObject Profile, JsonObject Settings);

    /// <summary>Moves old settings into place. Runs once a start, and does nothing when there are none.</summary>
    /// <param name="data">The launcher's settings, which take over the old update choice.</param>
    /// <param name="isFirstStart">Whether the launcher has no settings of the current kind yet.</param>
    public static void MoveIntoSettings(LauncherData data, bool isFirstStart)
    {
        Try(() =>
        {
            string oldSettings = Path.Combine(PathHelper.DataPath, OLD_SETTINGS_FILE);

            if (!File.Exists(oldSettings))
                return;

            if (isFirstStart && ReadJson(oldSettings)?["AutoDownloadUpdates"] is JsonValue value && value.TryGetValue(out bool auto))
                data.AutoInstallUpdates = auto;

            data.Save();
            File.Delete(oldSettings);
        });

        Try(() =>
        {
            if (!Directory.Exists(OldProfiles) || Directory.Exists(KeptProfiles))
                return;

            Directory.CreateDirectory(PathHelper.SettingsPath);
            Directory.Move(OldProfiles, KeptProfiles);
        });

        foreach (OldProfile old in ReadProfiles())
        {
            if (old.Settings[PASSWORD] is not JsonValue saved || saved.ToString().Length == 0)
                continue;

            Try(() =>
            {
                old.Settings[PASSWORD] = string.Empty;
                File.WriteAllText(old.SettingsFile, old.Settings.ToJsonString());
            });
        }
    }

    /// <summary>
    /// Deletes files that are now packed inside the launcher. Only a packed launcher does this, since one run from a
    /// build folder still needs them.
    /// </summary>
    public static void DeleteLooseFiles()
    {
        if (!Updater.IsPacked || PathHelper.IsMacAppBundle)
            return;

        foreach (string file in looseFiles.SelectMany(pattern => Directory.GetFiles(PathHelper.LauncherPath, pattern)))
            Try(() => File.Delete(file));

        string update = Path.Combine(PathHelper.LauncherPath, "update");

        if (Directory.Exists(update) && Directory.GetFiles(update, "ParadiseUOUpdater*").Length > 0)
            Try(() => Directory.Delete(update, true));
    }

    /// <summary>Gives an account the settings of the newest old profile with its username.</summary>
    public static void ClaimProfile(string username, Account account)
    {
        OldProfile? old = ReadProfiles().FirstOrDefault(profile =>
            string.Equals(Text(profile.Settings, "username"), username, StringComparison.OrdinalIgnoreCase));

        if (old == null)
            return;

        Try(() =>
        {
            account.ExtraArguments = Text(old.Profile, "AdditionalArgs");
            old.Settings["username"] = string.Empty;
            Directory.CreateDirectory(account.FolderPath);
            File.WriteAllText(account.ClientSettingsPath, old.Settings.ToJsonString());
            File.Delete(old.SettingsFile);
            File.Delete(old.ProfileFile);

            if (!Directory.EnumerateFiles(KeptProfiles, "*", SearchOption.AllDirectories).Any())
                Directory.Delete(KeptProfiles, true);
        });
    }

    /// <summary>The UO folders that old profiles pointed to.</summary>
    public static string[] UltimaFolders() =>
        ReadProfiles().Select(old => Text(old.Settings, "ultimaonlinedirectory")).Where(folder => folder.Length > 0).Distinct().ToArray();

    /// <summary>The address the newest old profile connected to, to suggest on first start.</summary>
    public static string ServerAddress() =>
        ReadProfiles().Select(old => Text(old.Settings, "ip"))
            .FirstOrDefault(address => address.Length > 0 && address != "127.0.0.1", string.Empty);

    /// <summary>Reads the kept profiles, the one saved last first.</summary>
    private static List<OldProfile> ReadProfiles()
    {
        var found = new List<OldProfile>();

        if (!Directory.Exists(KeptProfiles))
            return found;

        Try(() =>
        {
            foreach (string file in Directory.GetFiles(KeptProfiles, "*.json").OrderByDescending(File.GetLastWriteTimeUtc))
            {
                JsonObject? profile = ReadJson(file);
                string name = profile == null ? string.Empty : Text(profile, "SettingsFile");
                string settingsFile = Path.Combine(KeptProfiles, "Settings", Path.GetFileName(name) + ".json");

                if (name.Length > 0 && ReadJson(settingsFile) is { } settings)
                    found.Add(new OldProfile(file, settingsFile, profile!, settings));
            }
        });

        return found;
    }

    private static JsonObject? ReadJson(string file)
    {
        try
        {
            return File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file)) as JsonObject : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
            return null;
        }
    }

    private static string Text(JsonObject json, string name) =>
        json[name] is JsonValue value && value.TryGetValue(out string? text) ? text ?? string.Empty : string.Empty;

    /// <summary>Tidying is never worth failing to start over, so a file that can't be moved is left for next time.</summary>
    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
        }
    }
}
