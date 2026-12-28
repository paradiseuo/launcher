using System.IO;
using Avalonia.Controls;

namespace TazUOLauncher;

/// <summary>Names an account's settings and saves them to one file.</summary>
internal sealed class ExportSettingsWindow : DialogWindow
{
    private readonly Account account;
    private readonly TextBox name = Ui.Box();
    private readonly Button export;

    public string ExportName => (name.Text ?? string.Empty).Trim();

    public ExportSettingsWindow(Account account) : base($"Export settings of {account.DisplayName}")
    {
        this.account = account;
        name.MaxLength = SettingsExport.MAX_NAME_LENGTH;

        Body.Children.AddRange(
        [
            Ui.Line("This saves the account's options, macros, and hotkeys to one file, with its characters' windows, dress, and looting lists. The username and password aren't in it."),
            Ui.Field("Name", name),
            Ui.Line("If this is a backup, keep a copy of the file somewhere else too.", Ui.Warning),
            Ui.Button("Open Exports Folder", OpenExports)
        ]);
        export = AddButtons("Export", Export);

        name.TextChanged += (_, _) => Check();
        Opened += (_, _) => name.Focus();
        Check();
    }

    /// <summary>Makes the folder if it isn't there yet, and shows it.</summary>
    internal static void OpenExports()
    {
        Directory.CreateDirectory(SettingsExport.FolderPath);
        WebLinks.OpenFolder(SettingsExport.FolderPath);
    }

    /// <summary>Types a name, to show the window's messages in the screen check.</summary>
    internal void Try(string text) => name.Text = text;

    private void Check()
    {
        string? problem = ExportName.Length == 0 ? null : SettingsExport.FindProblem(ExportName);
        ShowError(problem);
        export.IsEnabled = ExportName.Length > 0 && problem == null;
    }

    private async void Export()
    {
        if (!export.IsEnabled)
            return;

        // An open game only saves its latest settings when it closes.
        if (UpdateHelper.IsClientRunning())
        {
            ShowError(CONSTANTS.NOTICE_CLOSE_TO_EXPORT);
            return;
        }

        string chosen = ExportName;

        if (SettingsExport.Exists(chosen) && !await Utility.ShowConfirmationDialog(this, "Replace Export", $"There's already an export named \"{chosen}\". Replace it?"))
            return;

        if (SettingsExport.Save(account, chosen))
            Finish();
        else
            ShowError(CONSTANTS.EXPORT_FAILED);
    }
}
