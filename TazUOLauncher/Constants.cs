namespace TazUOLauncher;

internal static class CONSTANTS {
    public const string MAIN_CHANNEL_RELEASE_URL = "https://api.github.com/repos/paradiseuo/client/releases/latest";
    public const string LAUNCHER_RELEASE_URL = "https://api.github.com/repos/paradiseuo/launcher/releases/latest";
    // A small file TUO-Deploy publishes beside each client release, holding just its version. Release files
    // aren't counted against GitHub's API limit, so the launcher can check this every minute and only asks the
    // API (60 requests an hour per connection) when the version actually changes.
    public const string CLIENT_VERSION_FILE_URL = "https://github.com/paradiseuo/client/releases/latest/download/version.txt";
    public const string LAUNCHER_LATEST_URL = "https://github.com/paradiseuo/launcher/releases/latest";
    public const string WIKI_URL = "https://paradiseuo.com";
    public const string PATCH_NOTES_URL = WIKI_URL + "/patch_notes";
    public const string PATCH_NOTES_SOURCE_URL = WIKI_URL + "/s/en/patch_notes";
    public const string REMOTE_VERSION_FORMAT = "Remote Version: {0}";
    public const string LOCAL_VERSION_FORMAT = "Local Version: {0}";
    public const string CLIENT_DIRECTORY_NAME = "ParadiseUO";
    public const string ZIP_STARTS_WITH = "ParadiseUO";
    public const string CLASSIC_EXE_NAME = "ClassicUO";
    public const string NATIVE_EXECUTABLE_NAME = "ParadiseUO";
    public const string PROCESS_NAME = "ParadiseUO";

    /// <summary>
    /// Raise this when the server moves. Every launcher then asks for the new address, which is never written in the
    /// launcher itself.
    /// </summary>
    public const int SERVER_ADDRESS_REVISION = 1;

    public const string LAUNCHER_VERSION_FORMAT = "Launcher Version: {0}";
    public const string UO_INSTALLER_URL = "https://downloads.eamythic.com/uo/installers/UOClassicSetup_7_0_24_0.exe";
    public const string UO_DOWNLOAD_PAGE_URL = "https://uo.com/Client-Download/";

    public const string PLAY = "PLAY";
    public const string UPDATE = "UPDATE";
    public const string RESTART = "RESTART";

    public const string NOTICE_DOWNLOADING_LAUNCHER = "Updating the launcher: {0}%";
    public const string NOTICE_DOWNLOADING_CLIENT = "Installing the game: {0}%";
    public const string NOTICE_LAUNCHER_UPDATE = "A launcher update is available.";
    public const string NOTICE_LAUNCHER_READY = "The launcher update is ready. Restart to finish.";
    public const string NOTICE_LAUNCHER_FAILED = "The launcher update failed to download.";
    public const string NOTICE_CLIENT_MISSING = "The game isn't installed yet.";
    public const string NOTICE_CLIENT_UPDATE = "A game update is available.";
    public const string NOTICE_CLIENT_PUBLISHING = "A game update is still being uploaded. It will install in a few minutes.";
    public const string NOTICE_CLIENT_FAILED = "The game update failed to download.";
    public const string NOTICE_CLIENT_WAITING = "A game update will install when the game closes.";
    public const string NOTICE_NO_SERVER = "Can't reach the server. It may be restarting, or its address in Options may be wrong.";
    public const string NOTICE_CHECKING_SERVER = "Checking the server...";
    public const string NOTICE_BAD_ADDRESS = "The server's address isn't valid.";
    public const string NOTICE_CLOSE_TO_COPY = "Close the game first. It saves its settings when it closes, which would undo the copy.";
    public const string NOTICE_COPY_FAILED = "Some of the settings couldn't be copied. The old ones are in the account's \"before copying\" folder.";
    public const string NOTICE_CLOSE_TO_EXPORT = "Close the game first. Its latest settings are only saved when it closes.";
    public const string NOTICE_CLOSE_TO_IMPORT = "Close the game first. It saves its settings when it closes, which would undo the import.";
    public const string NOTICE_START_FAILED = "The game could not be started.";

    public const string EXPORT_NUMBER_NAME = "Choose a name that says what this is. An account's number can change.";
    public const string EXPORT_BAD_NAME = "A file can't have that name. Leave out periods at the start or end, and any of these: < > : \" / \\ | ? *";
    public const string EXPORT_FAILED = "The settings couldn't be exported. The disk may be full.";
    public const string EXPORT_DONE = "Exported as \"{0}\".";
    public const string IMPORT_DAMAGED = "That file is damaged. Nothing was changed.";
    public const string IMPORT_NO_BACKUP = "The settings the account has now couldn't be saved first, so nothing was changed. The disk may be full.";
    public const string IMPORT_FAILED = "Some of the settings couldn't be imported. To go back, import the newest export that starts with \"Before importing\".";

    public const string BUTTON_UPDATE = "Update";
    public const string BUTTON_TRY_AGAIN = "Try Again";
    public const string BUTTON_RESTART = "Restart Launcher";
    public const string BUTTON_DOWNLOAD = "Download";
    public const string BUTTON_INSTALL = "Install";

    public const string UO_SEARCHING = "Looking for Ultima Online inside this launcher's folder and beside it...";
    public const string UO_UNPATCHED = "Found Ultima Online, but it hasn't finished patching: {0}";
    public const string UO_WRONG_FOLDER = "Ultima Online isn't in that folder. Choose the one with client.exe in it.";
    public const string UO_LOST = "Ultima Online is no longer in {0}";

    public const string ADDRESS_INVALID = "That doesn't look like an address.";
    public const string ADDRESS_CHECKING = "Checking...";
    public const string ADDRESS_NO_ANSWER = "Nothing answers there. Check it for typos, or continue if the server is down.";

    public const string LOGIN_USERNAME_MISSING = "Enter a username.";
    public const string LOGIN_PASSWORD_MISSING = "Enter a password.";
    public const string LOGIN_PASSWORDS_DIFFER = "The two passwords don't match.";
    public const string LOGIN_DUPLICATE = "That account is already in the launcher.";
    public const string LOGIN_BAD_USERNAME = "A username can't have spaces, accented letters, or any of these: < > : \" / \\ | ? *";
    public const string LOGIN_BAD_PASSWORD = "A password can't have accented letters or symbols that aren't on a US keyboard.";
}
