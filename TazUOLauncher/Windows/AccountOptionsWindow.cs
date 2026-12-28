using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace TazUOLauncher;

/// <summary>One account's options, opened from its card.</summary>
internal sealed class AccountOptionsWindow : DialogWindow
{
    private readonly Account account;
    private readonly ClientSettings settings;
    private readonly CheckBox hide;
    private readonly CheckBox ask;
    private readonly CheckBox reconnect;
    private readonly CheckBox music;
    private readonly NumericUpDown seconds;

    public AccountOptionsWindow(Account account) : base($"Options for {account.DisplayName}")
    {
        this.account = account;
        settings = ClientSettings.Load(account);

        hide = Ui.Check("Hide username", account.HideUsername, "Shows only the first three letters, for streaming.");
        ask = Ui.Check("Ask for the password every time", account.AskForPassword,
            "The launcher forgets the password, and you type it in the game.");
        reconnect = Ui.Check("Reconnect automatically", settings.Reconnect);
        music = Ui.Check("Login music", settings.LoginMusic);
        seconds = new NumericUpDown
        {
            Minimum = 1,
            Maximum = 60,
            Increment = 1,
            FormatString = "0",
            Value = settings.ReconnectSeconds,
            Width = 110
        };

        TextBlock wait = Ui.Line("Seconds between tries");
        wait.VerticalAlignment = VerticalAlignment.Center;
        var delay = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(26, -4, 0, 0),
            Children = { seconds, wait }
        };
        delay.IsVisible = settings.Reconnect;
        reconnect.IsCheckedChanged += (_, _) => delay.IsVisible = reconnect.IsChecked == true;

        Button copy = Ui.Button("Copy Settings From", CopySettings);
        Button export = Ui.Button("Export Settings", ExportSettings);
        Button import = Ui.Button("Import Settings", ImportSettings);
        export.HorizontalAlignment = import.HorizontalAlignment = HorizontalAlignment.Stretch;
        export.IsEnabled = Directory.Exists(account.FolderPath);
        Grid.SetColumn(import, 2);
        var files = new Grid { ColumnDefinitions = new ColumnDefinitions("*,8,*"), Children = { export, import } };
        Button change = Ui.Button("Change Password", ChangePassword);
        Button remove = Ui.Button("Remove Account", Remove, "danger");
        change.HorizontalAlignment = remove.HorizontalAlignment = HorizontalAlignment.Stretch;
        copy.HorizontalAlignment = HorizontalAlignment.Stretch;
        copy.Margin = new Thickness(0, 6, 0, 0);
        copy.IsEnabled = LauncherData.Current.ActiveAccounts.Any(other => other != account && Directory.Exists(other.FolderPath));

        Body.Children.AddRange([hide, ask, reconnect, delay, music, copy, files, change, remove]);
        AddButtons("Save", Save);
    }

    private async void CopySettings()
    {
        // An open game saves its own settings when it closes, which would undo the copy.
        if (UpdateHelper.IsClientRunning())
        {
            ShowError(CONSTANTS.NOTICE_CLOSE_TO_COPY);
            return;
        }

        var window = new CopySettingsWindow(account);
        await window.ShowDialog(this);

        // The options here are out of date now, and saving them would write over the new ones.
        if (window.IsDone)
            Finish();
    }

    private async void ExportSettings()
    {
        var window = new ExportSettingsWindow(account);
        await window.ShowDialog(this);

        if (window.IsDone)
            ShowMessage(string.Format(CONSTANTS.EXPORT_DONE, window.ExportName), Ui.Text);
    }

    private async void ImportSettings()
    {
        var window = new ImportSettingsWindow(account);
        await window.ShowDialog(this);

        // As after a copy, the options here are out of date.
        if (window.IsDone)
            Finish();
    }

    private async void ChangePassword()
    {
        if (await AskPassword())
            ask.IsChecked = false;
    }

    private async System.Threading.Tasks.Task<bool> AskPassword()
    {
        var window = new AccountWindow(LoginReason.ChangePassword, account.DisplayName);
        await window.ShowDialog(this);

        if (!window.IsDone)
            return false;

        account.SetPassword(window.Password);
        LauncherData.Current.Save();
        return true;
    }

    private async void Remove()
    {
        bool isSure = await Utility.ShowConfirmationDialog(this, "Remove Account",
            $"Remove {account.DisplayName} from the launcher?\n\n" +
            "Your characters stay safe on the server. The account's settings are kept too, in case you add it again.");

        if (!isSure)
            return;

        account.IsRemoved = true;
        account.EncryptedPassword = string.Empty;
        LauncherData.Current.Save();
        Finish();
    }

    private async void Save()
    {
        if (ask.IsChecked == true)
            account.ForgetPassword();
        else if (!account.HasPassword && !await AskPassword())
            return;
        else
            account.AskForPassword = false;

        account.HideUsername = hide.IsChecked == true;
        LauncherData.Current.Save();

        settings.Reconnect = reconnect.IsChecked == true;
        settings.ReconnectSeconds = (int)Math.Clamp(seconds.Value ?? 1, 1, 60);
        settings.LoginMusic = music.IsChecked == true;
        settings.Save();
        Finish();
    }
}
