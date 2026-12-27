using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Layout;

namespace TazUOLauncher;

/// <summary>Picks the account to copy settings from.</summary>
internal sealed class CopySettingsWindow : DialogWindow
{
    private readonly Account account;
    private readonly ComboBox choice;

    public CopySettingsWindow(Account account) : base($"Copy settings to {account.DisplayName}")
    {
        this.account = account;

        choice = new ComboBox
        {
            ItemsSource = LauncherData.Current.ActiveAccounts
                .Where(other => other != account && Directory.Exists(other.FolderPath))
                .ToList(),
            DisplayMemberBinding = new Avalonia.Data.Binding(nameof(Account.DisplayName)),
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        Body.Children.AddRange(
        [
            Ui.Field("Copy settings from", choice),
            Ui.Line("This replaces the account's options, macros, and hotkeys. Its login, characters, and window positions stay the same.", Ui.Dim)
        ]);
        AddButtons("Copy", Copy);
    }

    private void Copy()
    {
        if (choice.SelectedItem is not Account other)
            return;

        if (account.CopySettingsFrom(other))
            Finish();
        else
            ShowError(CONSTANTS.NOTICE_COPY_FAILED);
    }
}
