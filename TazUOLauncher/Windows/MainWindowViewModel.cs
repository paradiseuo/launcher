using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TazUOLauncher;

/// <summary>What the main window shows. The first two take the whole window until they're dealt with.</summary>
public enum LauncherScreen
{
    Ultima,
    Address,
    Main
}

/// <summary>Everything the main window shows that can change.</summary>
public class MainWindowViewModel : INotifyPropertyChanged
{
    /// <summary>Width of a card's Play button, which the download bar fills.</summary>
    private const double PLAY_WIDTH = 95;

    private LauncherScreen screen = LauncherScreen.Main;
    private string remoteVersion = string.Format(CONSTANTS.REMOTE_VERSION_FORMAT, "Checking...");
    private string localVersion = string.Format(CONSTANTS.LOCAL_VERSION_FORMAT, "Checking...");
    private string? notice;
    private string? noticeButton;
    private string playText = CONSTANTS.PLAY;
    private bool canPlay;
    private int? progress;

    public ObservableCollection<AccountCard> Accounts { get; } = [];

    public string LauncherVersion { get; } =
        string.Format(CONSTANTS.LAUNCHER_VERSION_FORMAT, TazUOLauncher.LauncherVersion.GetLauncherVersion().ToHumanReable());

    public LauncherScreen Screen
    {
        get => screen;
        set => Set(ref screen, value, [nameof(ShowsMain), nameof(ShowsUltima), nameof(ShowsAddress)]);
    }

    public bool ShowsMain => screen == LauncherScreen.Main;
    public bool ShowsUltima => screen == LauncherScreen.Ultima;
    public bool ShowsAddress => screen == LauncherScreen.Address;

    public string RemoteVersion
    {
        get => remoteVersion;
        set => Set(ref remoteVersion, value);
    }

    public string LocalVersion
    {
        get => localVersion;
        set => Set(ref localVersion, value);
    }

    public string? Notice
    {
        get => notice;
        set => Set(ref notice, value, [nameof(HasNotice)]);
    }

    public bool HasNotice => notice != null;

    public string? NoticeButton
    {
        get => noticeButton;
        set => Set(ref noticeButton, value, [nameof(HasNoticeButton)]);
    }

    public bool HasNoticeButton => noticeButton != null;

    /// <summary>The Play buttons' label, which names a launcher update's next step while one is waiting.</summary>
    public string PlayText
    {
        get => playText;
        set => Set(ref playText, value);
    }

    public bool CanPlay
    {
        get => canPlay;
        set => Set(ref canPlay, value);
    }

    /// <summary>How much of a download is done, from 0 to 100, or null when there is none.</summary>
    public int? Progress
    {
        get => progress;
        set => Set(ref progress, value is { } percent ? Math.Clamp(percent, 0, 100) : (int?)null,
            [nameof(IsDownloading), nameof(ProgressText), nameof(ProgressWidth)]);
    }

    public bool IsDownloading => progress != null;
    public string ProgressText => $"{progress ?? 0}%";
    public double ProgressWidth => PLAY_WIDTH * (progress ?? 0) / 100;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Set<T>(ref T field, T value, string[]? alsoChanged = null, [CallerMemberName] string name = "")
    {
        if (Equals(field, value))
            return;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

        foreach (string other in alsoChanged ?? [])
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(other));
    }
}

/// <summary>An account's card.</summary>
public class AccountCard : INotifyPropertyChanged
{
    internal AccountCard(Account account, MainWindowViewModel main)
    {
        Account = account;
        Main = main;
    }

    internal Account Account { get; }

    /// <summary>When Play was last pressed, so a double-click doesn't open the game twice.</summary>
    internal DateTime LastPlayed { get; set; }

    public MainWindowViewModel Main { get; }
    public string Name => Account.DisplayName;

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
}
