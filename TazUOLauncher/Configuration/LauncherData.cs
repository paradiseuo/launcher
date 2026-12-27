using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TazUOLauncher;

/// <summary>
/// Everything the launcher itself remembers, in <c>Settings/launcher.json</c>: the UO folder, the server's address, and
/// the accounts. Each account's game settings are in its own folder beside it.
/// </summary>
internal sealed class LauncherData
{
    private const string FILE_NAME = "launcher.json";

    private static readonly JsonSerializerOptions jsonOptions = new() { WriteIndented = true };

    /// <summary>The one loaded copy. <see cref="Load"/> fills it before any window opens.</summary>
    public static LauncherData Current { get; private set; } = new();

    public string UltimaFolder { get; set; } = string.Empty;

    /// <summary>The player said this folder is finished though the launcher couldn't tell.</summary>
    public bool TrustUltimaFolder { get; set; }

    public string ServerAddress { get; set; } = string.Empty;

    /// <summary>The <see cref="CONSTANTS.SERVER_ADDRESS_REVISION"/> this address was entered under.</summary>
    public int ServerAddressRevision { get; set; }

    public bool AutoInstallUpdates { get; set; } = true;
    public List<Account> Accounts { get; set; } = [];

    [JsonIgnore]
    public bool NeedsServerAddress =>
        ServerAddressRevision < CONSTANTS.SERVER_ADDRESS_REVISION || !TazUOLauncher.ServerAddress.TryParse(ServerAddress, out _);

    /// <summary>Whether the UO files are still where they were. A small check, done every minute.</summary>
    [JsonIgnore]
    public bool HasUltima =>
        TazUOLauncher.UltimaFolder.Check(UltimaFolder) == UltimaState.Ready
        || (TrustUltimaFolder && TazUOLauncher.UltimaFolder.IsUsable(UltimaFolder));

    /// <summary>The accounts on show. A removed one stays saved, so adding it again brings its settings back.</summary>
    [JsonIgnore]
    public IEnumerable<Account> ActiveAccounts => Accounts.Where(account => !account.IsRemoved);

    private static string FilePath => Path.Combine(PathHelper.SettingsPath, FILE_NAME);

    /// <summary>Reads the saved file into <see cref="Current"/>. A damaged file is copied aside first.</summary>
    /// <returns>Whether there was a saved file.</returns>
    public static bool Load()
    {
        Current = new LauncherData();

        if (!File.Exists(FilePath))
            return false;

        try
        {
            Current = JsonSerializer.Deserialize<LauncherData>(File.ReadAllText(FilePath)) ?? new LauncherData();
        }
        catch (JsonException e)
        {
            Console.Error.WriteLine(e);
            File.Copy(FilePath, FilePath + ".damaged", true);
        }

        return true;
    }

    /// <summary>Writes the file whole or not at all.</summary>
    public void Save()
    {
        try
        {
            Directory.CreateDirectory(PathHelper.SettingsPath);
            string staged = FilePath + ".tmp";
            File.WriteAllText(staged, JsonSerializer.Serialize(this, jsonOptions));
            File.Move(staged, FilePath, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
        }
    }

    public void SetUltimaFolder(string folder, bool isTrusted)
    {
        UltimaFolder = folder;
        TrustUltimaFolder = isTrusted;
        Save();
    }

    public void SetServerAddress(string address)
    {
        ServerAddress = address.Trim();
        ServerAddressRevision = CONSTANTS.SERVER_ADDRESS_REVISION;
        Save();
    }

    /// <summary>Finds an account by username, removed ones included, ignoring case.</summary>
    public Account? Find(string username) =>
        Accounts.FirstOrDefault(account => string.Equals(account.Username, username, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Adds an account, or brings back a removed one with its settings. A new one starts from the settings of an old
    /// launcher profile with the same username, if there is one.
    /// </summary>
    public Account Add(string username, string password)
    {
        Account? account = Find(username);

        if (account == null)
        {
            account = new Account { Folder = NextFolder(), Username = username };
            Accounts.Add(account);
            OldFiles.ClaimProfile(username, account);
        }

        account.IsRemoved = false;
        account.SetPassword(password);
        Save();

        return account;
    }

    /// <summary>Folders are numbered because their names would otherwise give away the usernames.</summary>
    private string NextFolder()
    {
        for (int number = 1; ; number++)
        {
            string name = $"Account {number}";
            bool taken = Accounts.Any(account => string.Equals(account.Folder, name, StringComparison.OrdinalIgnoreCase));

            if (!taken && !Directory.Exists(Path.Combine(PathHelper.SettingsPath, name)))
                return name;
        }
    }
}
