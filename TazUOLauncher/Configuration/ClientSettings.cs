using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TazUOLauncher;

/// <summary>
/// The few settings in an account's <c>client.json</c> that the launcher shows. The client owns that file, so everything
/// else in it is kept as it is.
/// </summary>
internal sealed class ClientSettings
{
    private const string RECONNECT = "reconnect";
    private const string RECONNECT_TIME = "reconnect_time";
    private const string LOGIN_MUSIC = "login_music";

    private static readonly JsonSerializerOptions jsonOptions = new() { WriteIndented = true };

    private readonly string path;
    private readonly JsonObject json;

    public bool Reconnect { get; set; }
    public int ReconnectSeconds { get; set; }
    public bool LoginMusic { get; set; }

    private ClientSettings(string path, JsonObject json)
    {
        this.path = path;
        this.json = json;
        Reconnect = Read(RECONNECT, false);
        ReconnectSeconds = Math.Clamp(Read(RECONNECT_TIME, 1), 1, 60);
        LoginMusic = Read(LOGIN_MUSIC, false);
    }

    public static ClientSettings Load(Account account)
    {
        JsonObject? json = null;

        try
        {
            if (File.Exists(account.ClientSettingsPath))
                json = JsonNode.Parse(File.ReadAllText(account.ClientSettingsPath)) as JsonObject;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
        }

        return new ClientSettings(account.ClientSettingsPath, json ?? new JsonObject());
    }

    public void Save()
    {
        json[RECONNECT] = Reconnect;
        json[RECONNECT_TIME] = ReconnectSeconds;
        json[LOGIN_MUSIC] = LoginMusic;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, json.ToJsonString(jsonOptions));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(e);
        }
    }

    private T Read<T>(string name, T fallback) =>
        json[name] is JsonValue value && value.TryGetValue(out T? found) && found != null ? found : fallback;
}
