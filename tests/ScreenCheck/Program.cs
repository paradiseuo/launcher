using System.IO.Compression;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using TazUOLauncher;

// Checks how the launcher keeps its settings, then saves a picture of every screen to the folder given.
string output = Directory.CreateDirectory(args.Length > 0 ? args[0] : "screens").FullName;
string keys = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "..", $".keys-{Guid.NewGuid():N}")).FullName;
PasswordVault.KeyFolderOverride = keys;

if (Directory.Exists(PathHelper.SettingsPath))
    Directory.Delete(PathHelper.SettingsPath, true);

CheckAddresses();
CheckOldProfiles();
CheckUltimaFolders();
CheckAccounts();
CheckExports();
CheckShortcut();
CheckHalfPublishedRelease();

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .WithInterFont()
    .SetupWithoutStarting();

TakePictures();
Console.WriteLine("Screen check passed.");

static void CheckAddresses()
{
    Require(ServerAddress.TryParse(" 10.0.0.5 ", out var plain) && plain is { Host: "10.0.0.5", Port: 2593 }, "a plain address");
    Require(ServerAddress.TryParse("play.example.com:2600", out var named) && named is { Host: "play.example.com", Port: 2600 }, "a port");
    Require(!ServerAddress.TryParse("", out _), "an empty address");
    Require(!ServerAddress.TryParse("not an address", out _), "words");
    Require(!ServerAddress.TryParse("10.0.0.5:99999", out _), "a port out of range");
}

static void CheckShortcut()
{
    string entry = LinuxShortcut.BuildEntry("/games/My $hard 100%/ParadiseUOLauncher", "/icons/paradiseuo.png");
    Require(entry.Contains("Exec=\"/games/My \\\\$hard 100%%/ParadiseUOLauncher\"\n"), "a shortcut to a folder with odd letters");
    Require(entry.Contains("Icon=/icons/paradiseuo.png\n"), "the shortcut's icon");
}

static void CheckHalfPublishedRelease()
{
    var zip = new GitHubReleaseData.Asset { name = PlatformHelper.GetPlatformZipName(), browser_download_url = "https://example.com" };
    var other = new GitHubReleaseData.Asset { name = "other-system.zip", browser_download_url = "https://example.com" };
    Require(!UpdateHelper.HasClientZip(new GitHubReleaseData()), "a release with no files yet");
    Require(!UpdateHelper.HasClientZip(new GitHubReleaseData { assets = [other] }), "a release still missing this system's zip");
    Require(UpdateHelper.HasClientZip(new GitHubReleaseData { assets = [other, zip] }), "a finished release");
}

static void CheckOldProfiles()
{
    string profiles = Path.Combine(PathHelper.DataPath, "Profiles");
    Directory.CreateDirectory(Path.Combine(profiles, "Settings"));
    File.WriteAllText(Path.Combine(PathHelper.DataPath, "launcherdata.json"), "{\"AutoDownloadUpdates\":false}");
    File.WriteAllText(Path.Combine(profiles, "a.json"), "{\"Name\":\"Main\",\"SettingsFile\":\"b\",\"AdditionalArgs\":\"-fps 120\"}");
    File.WriteAllText(Path.Combine(profiles, "Settings", "b.json"),
        "{\"username\":\"Merrick\",\"password\":\"1-AB\",\"ip\":\"10.0.0.5\",\"ultimaonlinedirectory\":\"/uo\",\"reconnect\":true,\"fps\":90}");

    bool hadSettings = LauncherData.Load();
    OldFiles.MoveIntoSettings(LauncherData.Current, !hadSettings);
    string moved = Path.Combine(PathHelper.SettingsPath, "Old Profiles", "Settings", "b.json");

    Require(!hadSettings && !LauncherData.Current.AutoInstallUpdates, "the old update choice was kept");
    Require(!Directory.Exists(profiles) && !File.Exists(Path.Combine(PathHelper.DataPath, "launcherdata.json")), "old files were moved");
    Require(File.Exists(moved) && !File.ReadAllText(moved).Contains("1-AB"), "old passwords were removed");
    Require(OldFiles.ServerAddress() == "10.0.0.5" && OldFiles.UltimaFolders().SequenceEqual(["/uo"]), "old settings are suggested");
}

static void CheckAccounts()
{
    LauncherData data = LauncherData.Current;
    Account first = data.Add("merrick", "secret word");
    Account second = data.Add("rosalind", "another");
    data.Add("tamsin", "third");

    Require(first.Folder == "Account 1" && second.Folder == "Account 2", "folders are numbered");
    Require(first.ExtraArguments == "-fps 120" && ClientSettings.Load(first).Reconnect, "an old profile's settings were claimed");
    Require(!Directory.Exists(Path.Combine(PathHelper.SettingsPath, "Old Profiles")), "a claimed profile is cleared away");
    Require(JsonNode.Parse(File.ReadAllText(first.ClientSettingsPath))!["fps"]!.GetValue<int>() == 90, "other settings survive");

    ClientSettings settings = ClientSettings.Load(first);
    settings.ReconnectSeconds = 7;
    settings.Save();
    Require(ClientSettings.Load(first).ReconnectSeconds == 7, "client settings are saved");

    string saved = string.Concat(Directory.GetFiles(PathHelper.SettingsPath, "*.json", SearchOption.AllDirectories).Select(File.ReadAllText));
    Require(!saved.Contains("merrick", StringComparison.OrdinalIgnoreCase) && !saved.Contains("secret word"), "logins are never saved in plain text");

    Require(LauncherData.Load() && LauncherData.Current.Find("MERRICK")?.Username == "merrick", "accounts are read back");
    data = LauncherData.Current;
    Account again = data.Find("merrick")!;
    again.IsRemoved = true;
    Require(data.ActiveAccounts.Count() == 2, "a removed account is hidden");
    Require(data.Add("Merrick", "secret word").Folder == "Account 1", "a removed account gets its settings back");
    data.Find("rosalind")!.HideUsername = true;
    Require(data.Find("rosalind")!.DisplayName == "ros****", "a hidden name shows three letters");
    data.Save();

    Directory.CreateDirectory(Path.Combine(first.FolderPath, "Ysolde"));
    Directory.CreateDirectory(second.FolderPath);
    File.WriteAllText(Path.Combine(first.FolderPath, "options.json"), "mine");
    File.WriteAllText(Path.Combine(first.FolderPath, "last_character.json"), "Ysolde");
    File.WriteAllText(Path.Combine(second.FolderPath, "options.json"), "old");
    Require(second.CopySettingsFrom(first), "settings are copied");
    Require(File.ReadAllText(Path.Combine(second.FolderPath, "options.json")) == "mine", "the other account's options are used");
    Require(File.ReadAllText(Path.Combine(second.FolderPath, "before copying", "options.json")) == "old", "the replaced options are kept");
    Require(!File.Exists(Path.Combine(second.FolderPath, "last_character.json")) && !Directory.Exists(Path.Combine(second.FolderPath, "Ysolde")), "characters aren't copied");
}

static void CheckExports()
{
    LauncherData data = LauncherData.Current;
    Account from = data.Find("merrick")!;
    Account to = data.Find("rosalind")!;

    foreach (string bad in new[] { "Account 2", "account", "3", "#3", "a/b", "../up", "ends.", ".hidden", "CON", "what?" })
        Require(SettingsExport.FindProblem(bad) != null, $"an export can't be named {bad}");

    foreach (string good in new[] { "Ysolde main setup", "Merrick's 2nd try", "Account 2 archer", "v1.2" })
        Require(SettingsExport.FindProblem(good) == null, $"an export can be named {good}");

    Put(from, "options.json", "new options");
    Put(from, "client.json", "{\"username\":\"merrick\",\"password\":\"1-AB\",\"ip\":\"10.0.0.5\",\"ultimaonlinedirectory\":\"/uo\",\"fps\":90}");
    Put(from, "Ysolde/character.json", "her windows");
    Put(from, "Merrick/character.json", "his windows");
    Put(to, "options.json", "old options");
    Put(to, "macros.xml", "own macros");
    Put(to, "client.json", "{\"ip\":\"10.0.0.6\",\"fps\":60}");
    Put(to, "ysolde/character.json", "older windows");

    Require(SettingsExport.Save(from, "Ysolde main setup"), "settings are exported");
    string file = Path.Combine(SettingsExport.FolderPath, "Ysolde main setup.zip");
    string inside;

    using (ZipArchive zip = ZipFile.OpenRead(file))
    {
        Require(zip.Entries.All(entry => !entry.Name.Contains("last_character")), "the last character played isn't exported");
        inside = string.Concat(zip.Entries.Select(entry =>
        {
            using var reader = new StreamReader(entry.Open());
            return reader.ReadToEnd();
        }));
    }

    Require(!inside.Contains("merrick") && !inside.Contains("1-AB") && !inside.Contains("10.0.0.5") && !inside.Contains("/uo"),
        "no login, address, or path is exported");

    File.WriteAllText(Path.Combine(SettingsExport.FolderPath, "holiday photos.zip"), "not a zip");
    SettingsExport export = SettingsExport.FindAll(out List<string> unreadable).Single();
    Require(unreadable.SequenceEqual(["holiday photos.zip"]), "a file that isn't an export is noticed");
    Require(export.Name == "Ysolde main setup" && export.Characters.SequenceEqual(["Merrick", "Ysolde"]), "an export says what's in it");
    Require(export.FindCharactersElsewhere(to).SequenceEqual(["Merrick"]), "another account's character is noticed");

    Require(export.ImportInto(to) == null, "settings are imported");
    Require(Get(to, "options.json") == "new options" && Get(to, "macros.xml") == "own macros", "the export's settings are used");
    Require(Get(to, "ysolde/character.json") == "her windows", "a character's settings go to the same name");
    Require(!Directory.Exists(Path.Combine(to.FolderPath, "Merrick")), "another account's character is left out");
    JsonNode client = JsonNode.Parse(Get(to, "client.json"))!;
    Require(client["fps"]!.GetValue<int>() == 90 && client["ip"]!.GetValue<string>() == "10.0.0.6", "what belongs to this computer stays");

    SettingsExport backup = SettingsExport.FindAll(out _).Single(found => found.Name == "Before importing Ysolde main setup");
    Require(backup.ImportInto(to) == null && Get(to, "options.json") == "old options", "an import can be undone");
    Require(SettingsExport.Exists("Before importing Ysolde main setup 2"), "a backup never replaces another");

    // A path that leads out of the account's folder, as only a tampered file would have.
    using (ZipArchive zip = ZipFile.Open(file, ZipArchiveMode.Update))
    foreach (string bad in new[] { "Account/../../escaped.json", "Characters/../escaped.json", "Account/..\\escaped.json" })
    {
        using var writer = new StreamWriter(zip.CreateEntry(bad).Open());
        writer.Write("escaped");
    }

    Require(SettingsExport.FindAll(out _).Single(found => found.Name == "Ysolde main setup").ImportInto(to) == null, "the rest still imports");
    Require(Directory.GetFiles(PathHelper.DataPath, "*escaped*", SearchOption.AllDirectories).Length == 0, "nothing is written outside the folder");

    // Damaged after it was listed: the start of the first settings file is overwritten.
    export = SettingsExport.FindAll(out _).Single(found => found.Name == "Ysolde main setup");
    byte[] bytes = File.ReadAllBytes(file);
    File.WriteAllBytes(file, bytes[..(bytes.Length / 2)]);
    Put(to, "options.json", "still here");
    Require(export.ImportInto(to) != null && Get(to, "options.json") == "still here", "a damaged export changes nothing");
    File.WriteAllBytes(file, bytes);

    void Put(Account account, string name, string text)
    {
        string path = Path.Combine(account.FolderPath, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    string Get(Account account, string name) => File.ReadAllText(Path.Combine(account.FolderPath, name));
}

static void CheckUltimaFolders()
{
    string folder = Path.Combine(PathHelper.DataPath, "Games", "UltimaOnline");
    Require(UltimaFolder.Find([]).State == UltimaState.Missing, "nothing is found before UO is installed");

    Directory.CreateDirectory(folder);
    Make("client.exe", 4);
    Make("tiledata.mul", 3);
    Require(UltimaFolder.Find([]) is { State: UltimaState.Unpatched }, "an unpatched install is noticed");
    Require(UltimaFolder.IsUsable(folder), "an unpatched install can be accepted by hand");

    foreach (string name in new[] { "hues.mul", "Cliloc.enu", "anim.mul", "artLegacyMUL.uop", "gumpartLegacyMUL.uop", "soundLegacyMUL.uop", "map0LegacyMUL.uop", "statics0.mul" })
        Make(name, 200);

    File.SetLastWriteTimeUtc(Path.Combine(folder, "anim.mul"), DateTime.UtcNow);
    Require(UltimaFolder.Find([]).State == UltimaState.Unpatched, "files still being written aren't ready");
    File.SetLastWriteTimeUtc(Path.Combine(folder, "anim.mul"), DateTime.UtcNow.AddHours(-1));
    Require(UltimaFolder.Find([]) is { State: UltimaState.Ready } found && found.Folder == folder, "a patched install is found");

    // Sizes only, with nothing written, so this takes no space.
    void Make(string name, int megabytes)
    {
        string path = Path.Combine(folder, name);
        using (FileStream file = File.Create(path))
            file.SetLength(megabytes * 1024L * 1024);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddHours(-1));
    }
}

void TakePictures()
{
    LauncherData data = LauncherData.Current;

    // Out of the launcher's reach, so the first screen has something to ask for.
    string games = Path.Combine(PathHelper.DataPath, "Games");
    string hidden = Path.Combine(keys, "Games");
    Directory.Move(games, hidden);
    Save("1-first-start-linux", new MainWindow(), window => window.UltimaSetup.ShowSteps(true));
    Save("2-first-start-windows", new MainWindow(), window =>
    {
        window.UltimaSetup.ShowSteps(false);
        window.UltimaSetup.ShowUnpatched("/home/player/Games/a folder with a rather long name/Electronic Arts/Ultima Online Classic");
    }, 0);

    Directory.Move(hidden, games);
    data.SetUltimaFolder(Path.Combine(PathHelper.DataPath, "Games", "UltimaOnline"), false);
    Save("3-address", new MainWindow());

    data.SetServerAddress("127.0.0.1:9");
    Save("4-main", new MainWindow(), window =>
    {
        window.View.CanPlay = true;
        window.View.Notice = CONSTANTS.NOTICE_NO_SERVER;
        window.View.NoticeButton = CONSTANTS.BUTTON_TRY_AGAIN;
    }, 12);

    data.Add("WWWWWWWWWWWWWWWWWWWWWWWWWWWWWW", "x");
    for (int i = 0; i < 6; i++)
        data.Add($"player{i}", "x");
    Save("5-main-downloading", new MainWindow(), window =>
    {
        window.View.Progress = 62;
        window.View.Notice = string.Format(CONSTANTS.NOTICE_DOWNLOADING_CLIENT, 62);
        window.View.NoticeButton = null;
    }, 12);

    var create = new AccountWindow(LoginReason.New);
    Save("6-new-account", create, _ => create.Try("bad name", "one", "two"), 0);
    Save("7-add-account", new AccountWindow(LoginReason.Existing), null, 0);
    Save("8-account-options", new AccountOptionsWindow(data.Find("merrick")!), null, 0);
    Save("9-options", new LauncherOptionsWindow(), null, 0);
    Save("10-copy-settings", new CopySettingsWindow(data.Find("merrick")!), null, 0);
    Save("11-export", new ExportSettingsWindow(data.Find("merrick")!), window => window.Try("Ysolde main setup"), 0);
    Save("12-export-bad-name", new ExportSettingsWindow(data.Find("WWWWWWWWWWWWWWWWWWWWWWWWWWWWWW")!), window => window.Try("Account 2"), 0);

    SettingsExport.Save(data.Find("merrick")!, new string('W', SettingsExport.MAX_NAME_LENGTH));
    Save("13-import", new ImportSettingsWindow(data.Find("rosalind")!), window => window.Choose(0), 0);
    Directory.Delete(SettingsExport.FolderPath, true);
    Save("14-import-none", new ImportSettingsWindow(data.Find("merrick")!), null, 0);
}

// Shows a window, lets it settle, changes it, and saves what it looks like.
void Save<T>(string name, T window, Action<T>? change = null, int seconds = 1) where T : Window
{
    window.Show();
    Settle(seconds);

    // Twice, since one of the window's own checks can finish in between and put its real notice back.
    for (int i = 0; i < 2; i++)
    {
        change?.Invoke(window);
        Settle(0);
    }

    using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException($"{name} drew nothing.");
    frame.Save(Path.Combine(output, name + ".png"));
    Console.WriteLine($"{name}: {frame.PixelSize}");
    window.Close();
}

static void Settle(int seconds)
{
    DateTime until = DateTime.UtcNow.AddSeconds(seconds);

    do
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Thread.Sleep(30);
    }
    while (DateTime.UtcNow < until);
}

static void Require(bool condition, string what)
{
    if (!condition)
        throw new InvalidOperationException($"Failed: {what}");
}
