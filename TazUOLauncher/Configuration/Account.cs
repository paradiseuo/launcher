using System;
using System.IO;
using System.Text.Json.Serialization;

namespace TazUOLauncher;

/// <summary>One login, shown as a card. Its username and password are only ever saved encrypted.</summary>
internal sealed class Account
{
    private const int VISIBLE_LETTERS = 3;
    private const string HIDDEN_LETTERS = "****";
    private const string LAST_CHARACTER_FILE = "last_character.json";

    /// <summary>The account's folder inside <c>Settings</c>, such as <c>Account 1</c>.</summary>
    public string Folder { get; set; } = string.Empty;

    public string EncryptedUsername { get; set; } = string.Empty;
    public string EncryptedPassword { get; set; } = string.Empty;
    public bool AskForPassword { get; set; }
    public bool HideUsername { get; set; }
    public bool IsRemoved { get; set; }

    /// <summary>Extra client arguments, carried over from an old profile. No window shows them.</summary>
    public string ExtraArguments { get; set; } = string.Empty;

    [JsonIgnore]
    public string Username
    {
        get => PasswordVault.Decrypt(EncryptedUsername);
        set => EncryptedUsername = PasswordVault.Encrypt(value);
    }

    [JsonIgnore]
    public bool HasPassword => PasswordVault.Decrypt(EncryptedPassword).Length > 0;

    /// <summary>The username as the launcher shows it. Always four stars, so its length isn't given away either.</summary>
    [JsonIgnore]
    public string DisplayName
    {
        get
        {
            string username = Username;

            // Settings copied to another computer arrive without the key.
            if (username.Length == 0)
                return Folder;

            int shown = Math.Min(VISIBLE_LETTERS, username.Length - 1);
            return HideUsername ? username[..shown] + HIDDEN_LETTERS : username;
        }
    }

    [JsonIgnore]
    public string FolderPath => Path.Combine(PathHelper.SettingsPath, Folder);

    /// <summary>The client's own settings file for this account, given to it with <c>-settings</c>.</summary>
    [JsonIgnore]
    public string ClientSettingsPath => Path.Combine(FolderPath, "client.json");

    /// <summary>
    /// Replaces this account's settings with another's. The login, the characters, and their windows stay as they are.
    /// </summary>
    /// <returns>Whether every file was copied.</returns>
    public bool CopySettingsFrom(Account other)
    {
        try
        {
            string backups = Directory.CreateDirectory(Path.Combine(FolderPath, "before copying")).FullName;

            // Characters are folders, so only the account's own settings are files here.
            foreach (string file in Directory.GetFiles(other.FolderPath))
            {
                string name = Path.GetFileName(file);

                if (name == LAST_CHARACTER_FILE)
                    continue;

                string target = Path.Combine(FolderPath, name);

                if (File.Exists(target))
                    File.Copy(target, Path.Combine(backups, name), true);

                File.Copy(file, target, true);
            }

            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
            return false;
        }
    }

    /// <summary>Saves the password, or only remembers to ask for it when it can't be encrypted.</summary>
    public void SetPassword(string password)
    {
        EncryptedPassword = PasswordVault.Encrypt(password);
        AskForPassword = EncryptedPassword.Length == 0;
    }

    public void ForgetPassword()
    {
        EncryptedPassword = string.Empty;
        AskForPassword = true;
    }
}
