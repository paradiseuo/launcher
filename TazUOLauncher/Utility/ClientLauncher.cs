using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace TazUOLauncher;

/// <summary>Starts the client logged in to an account's details.</summary>
internal static class ClientLauncher
{
    /// <summary>Starts the client, which logs in by itself unless the player has to type the password.</summary>
    /// <returns>What went wrong, or null when it started.</returns>
    public static string? Start(Account account)
    {
        LauncherData data = LauncherData.Current;
        string client = PathHelper.ClientExecutablePath();

        if (!File.Exists(client))
            return CONSTANTS.NOTICE_CLIENT_MISSING;

        if (!ServerAddress.TryParse(data.ServerAddress, out ServerAddress server))
            return CONSTANTS.NOTICE_BAD_ADDRESS;

        ClientHelper.TrySetPlusXUnix();

        if (!File.Exists(account.ClientSettingsPath))
            ClientSettings.Load(account).Save();

        var start = new ProcessStartInfo(client) { WorkingDirectory = PathHelper.ClientPath };

        void Add(string name, string? value = null)
        {
            start.ArgumentList.Add(name);

            if (value != null)
                start.ArgumentList.Add(value);
        }

        Add("-settings", account.ClientSettingsPath);
        Add("-skipupdatecheck");
        Add("-username", account.Username);

        if (!account.AskForPassword && account.HasPassword)
        {
            Add("-password_enc", account.EncryptedPassword);
            Add("-skiploginscreen");
        }

        Add("-ip", server.Host);
        Add("-port", server.Port.ToString());
        Add("-ultimaonlinedirectory", data.UltimaFolder);

        // The UO patcher can change the version at any time, so it's read fresh instead of being remembered.
        if (ClientVersionHelper.TryParseFromFile(Path.Combine(data.UltimaFolder, "client.exe"), out string version))
            Add("-clientversion", version);

        Add("-encryption", "0");
        Add("-plugins");
        Add("-launcher_account");

        if (account.HideUsername)
            Add("-hide_username");

        foreach (string extra in account.ExtraArguments.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            Add(extra);

        try
        {
            Process.Start(start);
            return null;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException)
        {
            Console.Error.WriteLine(e);
            return CONSTANTS.NOTICE_START_FAILED;
        }
    }
}
