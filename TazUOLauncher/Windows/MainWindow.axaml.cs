using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace TazUOLauncher;

/// <summary>
/// The launcher's window: the accounts and patch notes, or one of the two screens that must be dealt with first. It also
/// runs the updates.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>How long after Play a second press is taken for a double-click.</summary>
    private static readonly TimeSpan doubleClick = TimeSpan.FromSeconds(3);

    private readonly MainWindowViewModel view = new();
    private ClientStatus clientStatus = ClientStatus.INITIALIZING;
    private LauncherUpdateState launcherUpdate;

    /// <summary>A launcher update exists that this launcher can't put in place by itself.</summary>
    private bool launcherNeedsManualUpdate;

    private bool launcherDownloadFailed;
    private bool clientStillPublishing;
    private bool clientDownloadFailed;

    /// <summary>A client is waiting to be installed: an update, a first install, or a reinstall.</summary>
    private bool clientUpdateWaiting;

    private bool serverIsDown;

    /// <summary>The player pressed Try Again, and the server hasn't answered yet.</summary>
    private bool retryingServer;
    private string? startProblem;
    private bool checksInProgress;
    private string? launcherZip;
    private Action? noticeAction;

    /// <summary>The published version that last sent the minute check to the GitHub API, so each costs one query.</summary>
    private Version? lastQueriedVersion;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = view;

        UltimaSetup.Done += RefreshScreen;
        AddressSetup.Done += () =>
        {
            RefreshScreen();
            _ = CheckServerAsync();
        };

        RefreshAccounts();
        RefreshClientStatus();
        RefreshScreen();

        _ = LoadNewsAsync();
        _ = RunChecksAsync();
        _ = CheckServerAsync();

        Every(TimeSpan.FromHours(1), async () =>
        {
            await LoadNewsAsync();
            await RunChecksAsync();
        });
        Every(TimeSpan.FromMinutes(1), MinuteCheckAsync);
        Every(TimeSpan.FromSeconds(10), () => serverIsDown ? CheckServerAsync() : Task.CompletedTask);
    }

    internal MainWindowViewModel View => view;

    /// <summary>Runs a check again and again, never starting one before the last has ended.</summary>
    private static void Every(TimeSpan interval, Func<Task> check)
    {
        var timer = new DispatcherTimer { Interval = interval };
        timer.Tick += async (_, _) =>
        {
            timer.Stop();

            try
            {
                await check();
            }
            catch (Exception e)
            {
                Console.Error.WriteLine(e);
            }

            timer.Start();
        };
        timer.Start();
    }

    private async Task LoadNewsAsync() => NewsView.Fill(NewsPanel, await PatchNotes.GetMarkdownAsync());

    #region Screens and accounts

    /// <summary>Shows the first thing still missing: UO's files, then the server's address, then the launcher itself.</summary>
    private void RefreshScreen()
    {
        LauncherData data = LauncherData.Current;

        if (!data.HasUltima)
        {
            if (!view.ShowsUltima)
            {
                view.Screen = LauncherScreen.Ultima;
                UltimaSetup.Start(data.UltimaFolder);
            }

            return;
        }

        if (data.NeedsServerAddress)
        {
            if (!view.ShowsAddress)
            {
                view.Screen = LauncherScreen.Address;
                AddressSetup.Suggest(data.ServerAddress.Length > 0 ? data.ServerAddress : OldFiles.ServerAddress());
            }

            return;
        }

        view.Screen = LauncherScreen.Main;
    }

    internal void RefreshAccounts()
    {
        view.Accounts.Clear();

        foreach (Account account in LauncherData.Current.ActiveAccounts)
            view.Accounts.Add(new AccountCard(account, view));
    }

    private async Task CheckServerAsync()
    {
        if (!ServerAddress.TryParse(LauncherData.Current.ServerAddress, out ServerAddress server))
            return;

        serverIsDown = !await server.AnswersAsync();
        RefreshNotice();
    }

    /// <summary>Checks the server for Try Again, long enough for the player to see that something happened.</summary>
    private async Task RetryServerAsync()
    {
        retryingServer = true;
        RefreshNotice();
        await Task.WhenAll(CheckServerAsync(), Task.Delay(TimeSpan.FromSeconds(1)));
        retryingServer = false;
        RefreshNotice();
    }

    private static bool TryGetCard(object? sender, [NotNullWhen(true)] out AccountCard? card)
    {
        card = (sender as Control)?.DataContext as AccountCard;
        return card != null;
    }

    private async void PlayClicked(object? sender, RoutedEventArgs args)
    {
        switch (launcherUpdate)
        {
            case LauncherUpdateState.Available:
                await DownloadLauncherAsync();
                return;
            case LauncherUpdateState.ReadyToRestart:
                RestartIntoUpdate();
                return;
            case LauncherUpdateState.Downloading:
                return;
        }

        if (!TryGetCard(sender, out AccountCard? card) || DateTime.UtcNow - card.LastPlayed < doubleClick)
            return;

        RefreshScreen();

        if (!view.ShowsMain)
            return;

        if (card.Account.Username.Length == 0 && !await AskLostLoginAsync(card))
            return;

        card.LastPlayed = DateTime.UtcNow;
        startProblem = ClientLauncher.Start(card.Account);
        RefreshNotice();
    }

    private async Task<bool> AskLostLoginAsync(AccountCard card)
    {
        var window = new AccountWindow(LoginReason.Lost, card.Account.Folder);
        await window.ShowDialog(this);

        if (!window.IsDone)
            return false;

        card.Account.Username = window.Username;
        card.Account.SetPassword(window.Password);
        LauncherData.Current.Save();
        card.Refresh();
        return true;
    }

    private async void AccountOptionsClicked(object? sender, RoutedEventArgs args)
    {
        if (!TryGetCard(sender, out AccountCard? card))
            return;

        await new AccountOptionsWindow(card.Account).ShowDialog(this);
        RefreshAccounts();
    }

    private void NewAccountClicked(object? sender, RoutedEventArgs args) => AddAccount(LoginReason.New);

    private void AddAccountClicked(object? sender, RoutedEventArgs args) => AddAccount(LoginReason.Existing);

    private async void AddAccount(LoginReason reason)
    {
        var window = new AccountWindow(reason);
        await window.ShowDialog(this);

        if (!window.IsDone)
            return;

        LauncherData.Current.Add(window.Username, window.Password);
        RefreshAccounts();
    }

    private async void OptionsClicked(object? sender, RoutedEventArgs args) => await OpenOptionsAsync();

    private async Task OpenOptionsAsync()
    {
        var window = new LauncherOptionsWindow();
        await window.ShowDialog(this);

        if (!window.IsDone)
            return;

        RefreshScreen();
        _ = CheckServerAsync();

        if (window.WantsReinstall)
        {
            clientUpdateWaiting = true;
            await InstallClientAsync();
        }
        else
            await InstallClientIfAllowedAsync();
    }

    #endregion

    #region Updates

    private async Task RunChecksAsync()
    {
        if (checksInProgress)
            return;

        checksInProgress = true;

        try
        {
            RefreshClientStatus();
            await UpdateHelper.GetAllReleaseData(ReleaseChannel.MAIN);

            if (UpdateHelper.HaveData(ReleaseChannel.MAIN))
            {
                Version remote = UpdateHelper.ReleaseData[ReleaseChannel.MAIN].GetVersion();
                view.RemoteVersion = string.Format(CONSTANTS.REMOTE_VERSION_FORMAT, remote.ToHumanReable());
                clientUpdateWaiting |= remote > ClientHelper.LocalClientVersion;
            }

            // A launcher update restarts the launcher, so a client download now would only be cut off.
            if (await CheckLauncherAsync())
                return;

            await InstallClientIfAllowedAsync();
        }
        finally
        {
            checksInProgress = false;
            RefreshNotice();
        }
    }

    /// <summary>
    /// Asks GitHub for the full release data only when the published version file shows a newer client, and otherwise
    /// installs an update that was held back while a client ran. Also notices when UO's folder is gone.
    /// </summary>
    private async Task MinuteCheckAsync()
    {
        RefreshScreen();

        if (checksInProgress || view.IsDownloading || launcherUpdate != LauncherUpdateState.None)
            return;

        Version? published = await UpdateHelper.TryGetPublishedClientVersion();
        Version known = UpdateHelper.HaveData(ReleaseChannel.MAIN)
            ? UpdateHelper.ReleaseData[ReleaseChannel.MAIN].GetVersion()
            : new Version(0, 0, 0);

        if (published != null && published > known && published != lastQueriedVersion)
        {
            lastQueriedVersion = published;
            await LoadNewsAsync();
            await RunChecksAsync();
            return;
        }

        await InstallClientIfAllowedAsync();
    }

    private void RefreshClientStatus()
    {
        // Setting the version makes it read the installed one again.
        ClientHelper.LocalClientVersion = ClientHelper.LocalClientVersion;
        bool isInstalled = ClientHelper.ExecutableExists();
        clientStatus = isInstalled ? ClientStatus.READY : ClientStatus.NO_LOCAL_CLIENT;
        clientUpdateWaiting |= !isInstalled;
        view.LocalVersion = string.Format(CONSTANTS.LOCAL_VERSION_FORMAT,
            isInstalled ? ClientHelper.LocalClientVersion.ToHumanReable() : "None");
        RefreshNotice();
    }

    /// <summary>
    /// Installs a waiting client, unless the player installs updates by hand. Never while anyone is playing: with several
    /// clients open, it waits for the last to close.
    /// </summary>
    private async Task InstallClientIfAllowedAsync()
    {
        if (LauncherData.Current.AutoInstallUpdates && !UpdateHelper.IsClientRunning())
            await InstallClientAsync();
        else
            RefreshNotice();
    }

    private async Task InstallClientAsync()
    {
        if (!clientUpdateWaiting || view.IsDownloading || !UpdateHelper.HaveData(ReleaseChannel.MAIN))
            return;

        clientStillPublishing = !await UpdateHelper.FindClientZipAsync();

        if (clientStillPublishing)
        {
            RefreshNotice();
            return;
        }

        if (!await UpdateHelper.ProcessRunningShouldWeProceed(this))
            return;

        clientStatus = ClientStatus.DOWNLOAD_IN_PROGRESS;
        var finished = new TaskCompletionSource();
        UpdateHelper.DownloadAndInstallZip(ReleaseChannel.MAIN, TrackProgress(), finished.SetResult);
        await finished.Task;

        view.Progress = null;
        clientUpdateWaiting = false;
        RefreshClientStatus();
        clientDownloadFailed = UpdateHelper.ReleaseData[ReleaseChannel.MAIN].GetVersion() > ClientHelper.LocalClientVersion;
        clientUpdateWaiting |= clientDownloadFailed;
        RefreshNotice();
    }

    /// <summary>Finds a newer launcher, and downloads it if updates install by themselves.</summary>
    /// <returns>Whether the launcher will replace itself.</returns>
    private async Task<bool> CheckLauncherAsync()
    {
        if (launcherUpdate != LauncherUpdateState.None)
            return true;

        if (!UpdateHelper.HaveData(ReleaseChannel.LAUNCHER)
            || UpdateHelper.ReleaseData[ReleaseChannel.LAUNCHER].GetVersion() <= LauncherVersion.GetLauncherVersion())
            return false;

        // Without its updater, or inside a protected app bundle, the update can only be done by hand.
        if (!Updater.CanUpdate)
        {
            launcherNeedsManualUpdate = true;
            return false;
        }

        launcherUpdate = LauncherUpdateState.Available;

        if (LauncherData.Current.AutoInstallUpdates)
            await DownloadLauncherAsync();

        return launcherUpdate != LauncherUpdateState.None;
    }

    /// <summary>Downloads the new launcher. A failure hands Play back, so a broken update never locks anyone out.</summary>
    private async Task DownloadLauncherAsync()
    {
        if (view.IsDownloading)
            return;

        launcherUpdate = LauncherUpdateState.Downloading;
        launcherZip = await UpdateHelper.DownloadLauncherZip(TrackProgress());
        view.Progress = null;
        launcherDownloadFailed = launcherZip == null;
        launcherUpdate = launcherDownloadFailed ? LauncherUpdateState.None : LauncherUpdateState.ReadyToRestart;
        RefreshNotice();
    }

    private void RestartIntoUpdate()
    {
        if (launcherZip == null)
            return;

        try
        {
            Updater.Start(launcherZip);
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            launcherUpdate = LauncherUpdateState.None;
            launcherDownloadFailed = true;
            RefreshNotice();
            return;
        }

        (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();
    }

    private DownloadProgress TrackProgress()
    {
        view.Progress = 0;
        RefreshNotice();

        var progress = new DownloadProgress();
        progress.DownloadProgressChanged += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            int percent = (int)(progress.ProgressPercentage * 100);

            // A late report must not bring the bar back.
            if (!view.IsDownloading || view.Progress == percent)
                return;

            view.Progress = percent;
            RefreshNotice();
        });

        return progress;
    }

    #endregion

    #region Notice

    /// <summary>Shows the most pressing thing the player should know, with the button that deals with it.</summary>
    private void RefreshNotice()
    {
        view.PlayText = launcherUpdate switch
        {
            LauncherUpdateState.Available => CONSTANTS.UPDATE,
            LauncherUpdateState.ReadyToRestart => CONSTANTS.RESTART,
            _ => CONSTANTS.PLAY
        };
        view.CanPlay = !view.IsDownloading
                       && (launcherUpdate is LauncherUpdateState.Available or LauncherUpdateState.ReadyToRestart
                           || clientStatus == ClientStatus.READY);

        (view.Notice, view.NoticeButton, noticeAction) = FindNotice();
    }

    private (string? Text, string? Button, Action? OnClick) FindNotice()
    {
        if (view.IsDownloading)
        {
            string text = launcherUpdate == LauncherUpdateState.Downloading
                ? CONSTANTS.NOTICE_DOWNLOADING_LAUNCHER
                : CONSTANTS.NOTICE_DOWNLOADING_CLIENT;
            return (string.Format(text, view.Progress), null, null);
        }

        if (launcherUpdate == LauncherUpdateState.ReadyToRestart)
            return (CONSTANTS.NOTICE_LAUNCHER_READY, CONSTANTS.BUTTON_RESTART, RestartIntoUpdate);

        if (launcherUpdate == LauncherUpdateState.Available)
            return (CONSTANTS.NOTICE_LAUNCHER_UPDATE, CONSTANTS.BUTTON_UPDATE, () => _ = DownloadLauncherAsync());

        if (startProblem != null)
            return (startProblem, null, null);

        if (launcherDownloadFailed || launcherNeedsManualUpdate)
        {
            return (launcherDownloadFailed ? CONSTANTS.NOTICE_LAUNCHER_FAILED : CONSTANTS.NOTICE_LAUNCHER_UPDATE,
                CONSTANTS.BUTTON_DOWNLOAD, () => WebLinks.OpenURLInBrowser(CONSTANTS.LAUNCHER_LATEST_URL));
        }

        if (clientUpdateWaiting && clientStillPublishing)
            return (CONSTANTS.NOTICE_CLIENT_PUBLISHING, CONSTANTS.BUTTON_TRY_AGAIN, () => _ = InstallClientAsync());

        if (clientUpdateWaiting && clientDownloadFailed && !UpdateHelper.IsClientRunning())
            return (CONSTANTS.NOTICE_CLIENT_FAILED, CONSTANTS.BUTTON_TRY_AGAIN, () => _ = InstallClientAsync());

        if (clientStatus == ClientStatus.NO_LOCAL_CLIENT)
            return (CONSTANTS.NOTICE_CLIENT_MISSING, CONSTANTS.BUTTON_INSTALL, () => _ = RetryInstallAsync());

        if (clientUpdateWaiting)
        {
            return UpdateHelper.IsClientRunning()
                ? (CONSTANTS.NOTICE_CLIENT_WAITING, null, null)
                : (CONSTANTS.NOTICE_CLIENT_UPDATE, CONSTANTS.BUTTON_UPDATE, () => _ = InstallClientAsync());
        }

        if (retryingServer)
            return (CONSTANTS.NOTICE_CHECKING_SERVER, null, null);

        return serverIsDown
            ? (CONSTANTS.NOTICE_NO_SERVER, CONSTANTS.BUTTON_TRY_AGAIN, () => _ = RetryServerAsync())
            : (null, null, null);
    }

    /// <summary>Installs the game, asking GitHub about it first if that failed before.</summary>
    private async Task RetryInstallAsync()
    {
        if (!UpdateHelper.HaveData(ReleaseChannel.MAIN))
            await RunChecksAsync();

        await InstallClientAsync();
    }

    private void NoticeClicked(object? sender, RoutedEventArgs args) => noticeAction?.Invoke();

    #endregion
}
