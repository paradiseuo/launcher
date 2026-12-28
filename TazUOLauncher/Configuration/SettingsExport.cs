using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace TazUOLauncher;

/// <summary>
/// One account's settings in a single file that the player named, kept in <c>Settings/Exports</c>. It holds everything in
/// the account's folder, its characters included, and never the login, the server's address, or a path on this computer.
/// </summary>
internal sealed class SettingsExport
{
    public const int MAX_NAME_LENGTH = 60;

    private const string EXTENSION = ".zip";
    private const string BACKUP_PREFIX = "Before importing ";

    // What's inside the file.
    private const string DETAILS = "export.json";
    private const string ACCOUNT = "Account";
    private const string CHARACTERS = "Characters";
    private const int FORMAT = 1;

    /// <summary>Far more than any account's settings take, so a bad file can't fill the memory.</summary>
    private const int MAX_BYTES = 64 * 1024 * 1024;

    // The client's names for these files.
    private const string CLIENT_FILE = "client.json";
    private const string CHARACTER_FILE = "character.json";
    private const string LAST_CHARACTER_FILE = "last_character.json";

    private const string FORBIDDEN = "<>:\"/\\|?*";

    /// <summary>The parts of <c>client.json</c> that belong to a login or a computer, which stay as they are.</summary>
    private static readonly string[] localSettings =
    [
        "username", "password", "ip", "port", "ultimaonlinedirectory", "profilespath", "clientversion", "lastservernum",
        "last_server_name", "window_position", "force_driver", "plugins"
    ];

    private static readonly JsonSerializerOptions jsonOptions = new() { WriteIndented = true };

    private readonly string path;

    /// <summary>The name of the file, which the player can also change by renaming it.</summary>
    public string Name => Path.GetFileNameWithoutExtension(path);

    public DateTime Exported { get; }
    public IReadOnlyList<string> Characters { get; }

    public static string FolderPath => Path.Combine(PathHelper.SettingsPath, "Exports");

    private SettingsExport(string path, DateTime exported, IReadOnlyList<string> characters)
    {
        this.path = path;
        Exported = exported;
        Characters = characters;
    }

    /// <summary>Checks a name typed for a new export.</summary>
    /// <returns>What's wrong with it, or null when it can be used.</returns>
    public static string? FindProblem(string name)
    {
        // An account's number means nothing once the file is somewhere else.
        if (Regex.IsMatch(name, @"^(account)?\s*#?\s*\d*$", RegexOptions.IgnoreCase))
            return CONSTANTS.EXPORT_NUMBER_NAME;

        // Windows keeps a few names for itself.
        bool isReserved = Regex.IsMatch(name, @"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase);

        return !IsSafe(name) || name.StartsWith('.') || isReserved ? CONSTANTS.EXPORT_BAD_NAME : null;
    }

    public static bool Exists(string name) => File.Exists(PathOf(name));

    /// <summary>Exports an account under a name, replacing an export that already has it.</summary>
    /// <returns>Whether it was saved. Nothing is replaced if it wasn't.</returns>
    public static bool Save(Account account, string name)
    {
        string staged = PathOf(name) + ".tmp";

        try
        {
            Directory.CreateDirectory(FolderPath);

            using (var zip = new ZipArchive(File.Create(staged), ZipArchiveMode.Create))
            {
                var details = new JsonObject { ["format"] = FORMAT, ["exported"] = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) };
                Write(zip, DETAILS, ToBytes(details));

                foreach (string file in Directory.GetFiles(account.FolderPath))
                {
                    string fileName = Path.GetFileName(file);

                    if (fileName == LAST_CHARACTER_FILE)
                        continue;

                    if (fileName != CLIENT_FILE)
                        Write(zip, $"{ACCOUNT}/{fileName}", File.ReadAllBytes(file));
                    else if (Parse(File.ReadAllBytes(file)) is { } settings)
                        Write(zip, $"{ACCOUNT}/{fileName}", ToBytes(WithLocalSettings(settings, null)));
                }

                foreach (string character in CharacterFolders(account))
                foreach (string file in Directory.GetFiles(character))
                    Write(zip, $"{CHARACTERS}/{Path.GetFileName(character)}/{Path.GetFileName(file)}", File.ReadAllBytes(file));
            }

            File.Move(staged, PathOf(name), true);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
            TryDelete(staged);
            return false;
        }
    }

    /// <summary>Finds every export in the folder, newest first.</summary>
    /// <param name="unreadable">The names of files there that are damaged, or aren't exports.</param>
    public static List<SettingsExport> FindAll(out List<string> unreadable)
    {
        var found = new List<SettingsExport>();
        unreadable = [];

        if (!Directory.Exists(FolderPath))
            return found;

        foreach (string file in Directory.GetFiles(FolderPath))
        {
            if (!file.EndsWith(EXTENSION, StringComparison.OrdinalIgnoreCase))
                continue;

            if (Read(file) is { } export)
                found.Add(export);
            else
                unreadable.Add(Path.GetFileName(file));
        }

        return found.OrderByDescending(export => export.Exported).ToList();
    }

    /// <summary>
    /// The characters here that already have settings on another of the launcher's accounts, and none on this one. A
    /// character is only ever on one account, so importing theirs would leave a copy that nothing uses.
    /// </summary>
    public List<string> FindCharactersElsewhere(Account account)
    {
        HashSet<string> own = NamesOf(account);
        var others = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Account other in LauncherData.Current.Accounts)
        {
            if (other.Folder != account.Folder)
                others.UnionWith(NamesOf(other));
        }

        return Characters.Where(name => others.Contains(name) && !own.Contains(name)).ToList();
    }

    /// <summary>
    /// Replaces an account's settings with these, after exporting the ones it has. Its login stays, and so do characters
    /// that aren't in the file.
    /// </summary>
    /// <returns>What went wrong, or null when it worked.</returns>
    public string? ImportInto(Account account)
    {
        Dictionary<string, byte[]> files;

        // All of it is read before anything changes, so a damaged file changes nothing.
        try
        {
            files = ReadFiles();
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            Console.Error.WriteLine(e);
            return CONSTANTS.IMPORT_DAMAGED;
        }

        if (HasSettings(account) && !Save(account, BackupName()))
            return CONSTANTS.IMPORT_NO_BACKUP;

        try
        {
            List<string> elsewhere = FindCharactersElsewhere(account);
            Directory.CreateDirectory(account.FolderPath);

            foreach ((string entry, byte[] bytes) in files)
            {
                string[] parts = entry.Split('/');

                if (parts[0] == ACCOUNT)
                {
                    string target = Path.Combine(account.FolderPath, parts[1]);

                    if (parts[1] != CLIENT_FILE)
                        File.WriteAllBytes(target, bytes);
                    else if (Parse(bytes) is { } settings)
                        File.WriteAllBytes(target, ToBytes(WithLocalSettings(settings, File.Exists(target) ? Parse(File.ReadAllBytes(target)) : null)));
                }
                else if (!elsewhere.Contains(parts[1]))
                {
                    // The same character can be written with other capitals, which are another folder on Linux.
                    string folder = CharacterFolders(account)
                        .FirstOrDefault(old => string.Equals(Path.GetFileName(old), parts[1], StringComparison.OrdinalIgnoreCase))
                        ?? Path.Combine(account.FolderPath, parts[1]);

                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder, parts[2]), bytes);
                }
            }

            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
            return CONSTANTS.IMPORT_FAILED;
        }
    }

    private static SettingsExport? Read(string path)
    {
        try
        {
            using ZipArchive zip = ZipFile.OpenRead(path);

            if (zip.GetEntry(DETAILS) is not { } entry || Parse(ReadBytes(entry, MAX_BYTES)) is not { } details)
                return null;

            if (details["format"] is not JsonValue format || !format.TryGetValue(out int number) || number != FORMAT)
                return null;

            if (details["exported"] is not JsonValue date || !date.TryGetValue(out string? text)
                || !DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime exported))
                return null;

            List<string> characters = zip.Entries
                .Select(file => file.FullName)
                .Where(IsSettingsFile)
                .Select(file => file.Split('/'))
                .Where(parts => parts[0] == CHARACTERS)
                .Select(parts => parts[1])
                .Distinct()
                .Order()
                .ToList();

            return new SettingsExport(path, exported.ToLocalTime(), characters);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
        {
            Console.Error.WriteLine(e);
            return null;
        }
    }

    private Dictionary<string, byte[]> ReadFiles()
    {
        using ZipArchive zip = ZipFile.OpenRead(path);
        var files = new Dictionary<string, byte[]>();
        int left = MAX_BYTES;

        foreach (ZipArchiveEntry entry in zip.Entries.Where(entry => IsSettingsFile(entry.FullName)))
        {
            byte[] bytes = ReadBytes(entry, left);
            left -= bytes.Length;
            files[entry.FullName] = bytes;
        }

        return files;
    }

    /// <summary>Whether an entry is where an export keeps its files. Anything else is ignored, such as a path that leads out of the folder.</summary>
    private static bool IsSettingsFile(string entry)
    {
        string[] parts = entry.Split('/');

        return parts.All(IsSafe) && parts[^1] != LAST_CHARACTER_FILE
            && (parts is [ACCOUNT, _] or [CHARACTERS, _, _]);
    }

    private static bool IsSafe(string name) =>
        name.Length > 0 && !name.EndsWith('.') && name.Trim() == name && !name.Any(letter => char.IsControl(letter) || FORBIDDEN.Contains(letter));

    private static byte[] ReadBytes(ZipArchiveEntry entry, int limit)
    {
        using Stream stream = entry.Open();
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int count;

        while ((count = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            if (memory.Length + count > limit)
                throw new InvalidDataException("The export is too big.");

            memory.Write(buffer, 0, count);
        }

        return memory.ToArray();
    }

    private static void Write(ZipArchive zip, string name, byte[] bytes)
    {
        using Stream stream = zip.CreateEntry(name).Open();
        stream.Write(bytes, 0, bytes.Length);
    }

    /// <summary>Takes the login's and the computer's own settings out of a <c>client.json</c>, and puts in those of another.</summary>
    private static JsonObject WithLocalSettings(JsonObject settings, JsonObject? own)
    {
        foreach (string name in localSettings)
        {
            settings.Remove(name);

            if (own?[name] is { } value)
                settings[name] = value.DeepClone();
        }

        return settings;
    }

    private static JsonObject? Parse(byte[] bytes)
    {
        try
        {
            // The client can start a file with a byte order mark, which only the reader skips.
            using var reader = new StreamReader(new MemoryStream(bytes));
            return JsonNode.Parse(reader.ReadToEnd()) as JsonObject;
        }
        catch (JsonException e)
        {
            Console.Error.WriteLine(e);
            return null;
        }
    }

    private static byte[] ToBytes(JsonObject json) => System.Text.Encoding.UTF8.GetBytes(json.ToJsonString(jsonOptions));

    private static bool HasSettings(Account account) =>
        Directory.Exists(account.FolderPath) && (Directory.GetFiles(account.FolderPath).Length > 0 || CharacterFolders(account).Any());

    private static HashSet<string> NamesOf(Account account) =>
        CharacterFolders(account).Select(folder => Path.GetFileName(folder)).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> CharacterFolders(Account account) =>
        Directory.Exists(account.FolderPath)
            ? Directory.GetDirectories(account.FolderPath).Where(folder => File.Exists(Path.Combine(folder, CHARACTER_FILE)))
            : [];

    /// <summary>A name for the settings being replaced that no export has yet.</summary>
    private string BackupName()
    {
        string name = Name.StartsWith(BACKUP_PREFIX, StringComparison.Ordinal) ? Name : BACKUP_PREFIX + Name;
        string free = name;

        for (int number = 2; Exists(free); number++)
            free = $"{name} {number}";

        return free;
    }

    private static string PathOf(string name) => Path.Combine(FolderPath, name + EXTENSION);

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
        }
    }
}
