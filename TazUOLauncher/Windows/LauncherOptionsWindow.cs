using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace TazUOLauncher;

/// <summary>The launcher's own options: where UO is, the server's address, and updates.</summary>
internal sealed class LauncherOptionsWindow : DialogWindow
{
    private readonly TextBox folder = Ui.Box(LauncherData.Current.UltimaFolder);
    private readonly TextBox address = Ui.Box(LauncherData.Current.ServerAddress);
    private readonly CheckBox updates = Ui.Check("Install updates automatically", LauncherData.Current.AutoInstallUpdates);

    /// <summary>Whether the player asked for the game to be downloaded again.</summary>
    public bool WantsReinstall { get; private set; }

    public LauncherOptionsWindow() : base("Options")
    {
        folder.IsReadOnly = true;
        Button choose = Ui.Button("Choose", ChooseFolder);
        Grid.SetColumn(choose, 1);
        choose.Margin = new Thickness(6, 0, 0, 0);
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { folder, choose } };

        Button reinstall = Ui.Button("Reinstall the Game", () =>
        {
            WantsReinstall = true;
            Save();
        });
        reinstall.HorizontalAlignment = HorizontalAlignment.Stretch;
        reinstall.Margin = new Thickness(0, 6, 0, 0);

        Body.Children.AddRange([Ui.Field("Ultima Online folder", row), Ui.Field("Server address", address), updates, reinstall]);

        if (PlatformHelper.IsLinux)
            Body.Children.Add(ShortcutButton());

        AddButtons("Save", Save);
    }

    private Button ShortcutButton()
    {
        Button shortcut = null!;
        shortcut = Ui.Button("Create Shortcut", () =>
        {
            bool created = LinuxShortcut.TryCreate();
            ShowError(created ? null : CONSTANTS.SHORTCUT_FAILED);

            if (created)
                shortcut.Content = "Shortcut Created";
        });
        shortcut.HorizontalAlignment = HorizontalAlignment.Stretch;
        shortcut.Margin = new Thickness(0, 6, 0, 0);
        return shortcut;
    }

    private async void ChooseFolder()
    {
        string chosen = await Utility.OpenFolderDialog(this, "Choose your Ultima Online folder");

        if (chosen.Length == 0)
            return;

        if (UltimaFolder.Check(chosen) != UltimaState.Ready)
        {
            ShowError(UltimaFolder.Check(chosen) == UltimaState.Missing
                ? CONSTANTS.UO_WRONG_FOLDER
                : string.Format(CONSTANTS.UO_UNPATCHED, chosen));
            return;
        }

        ShowError(null);
        folder.Text = chosen;
    }

    private void Save()
    {
        LauncherData data = LauncherData.Current;

        if (!ServerAddress.TryParse(address.Text, out _))
        {
            WantsReinstall = false;
            ShowError(CONSTANTS.ADDRESS_INVALID);
            return;
        }

        data.AutoInstallUpdates = updates.IsChecked == true;

        if (!string.Equals(folder.Text, data.UltimaFolder, StringComparison.Ordinal))
            data.SetUltimaFolder(folder.Text ?? string.Empty, false);

        data.SetServerAddress(address.Text!);
        Finish();
    }
}
