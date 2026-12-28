using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;

namespace TazUOLauncher;

/// <summary>Picks an export and gives its settings to an account.</summary>
internal sealed class ImportSettingsWindow : DialogWindow
{
    private readonly Account account;
    private readonly ListBox choice;
    private readonly TextBlock none = Ui.Line("There are no exports yet. Export an account's settings, or put a file from another computer in the Exports folder.", Ui.Text);
    private readonly TextBlock skipped = Ui.Line(string.Empty, Ui.Warning);
    private readonly TextBlock unreadable = Ui.Line(string.Empty, Ui.Warning);
    private readonly Button import;

    public ImportSettingsWindow(Account account) : base($"Import settings to {account.DisplayName}")
    {
        this.account = account;

        choice = new ListBox
        {
            MaxHeight = 240,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            ItemTemplate = new FuncDataTemplate<SettingsExport>((export, _) => export == null ? new Panel() : Describe(export))
        };

        // Long names wrap instead of running off to the right.
        ScrollViewer.SetHorizontalScrollBarVisibility(choice, ScrollBarVisibility.Disabled);
        choice.SelectionChanged += (_, _) => ShowChoice();

        Body.Children.AddRange(
        [
            choice,
            none,
            skipped,
            unreadable,
            Ui.Line($"This replaces the settings of {account.DisplayName}. The ones it has now are exported first, so you can import them again to go back."),
            Ui.Button("Open Exports Folder", ExportSettingsWindow.OpenExports)
        ]);
        import = AddButtons("Import", Import);

        // A file can be put in the folder while this is open.
        Activated += (_, _) => Refresh();
        Refresh();
    }

    /// <summary>Picks an export by its place in the list, to show it in the screen check.</summary>
    internal void Choose(int index) => choice.SelectedIndex = index;

    private static StackPanel Describe(SettingsExport export)
    {
        string details = export.Exported.ToString("MMMM d, yyyy, h:mm tt", CultureInfo.InvariantCulture);

        if (export.Characters.Count > 0)
            details += "\n" + string.Join(", ", export.Characters);

        return new StackPanel { Spacing = 2, Margin = new Thickness(0, 2), Children = { Ui.Line(export.Name, Ui.Text), Ui.Line(details) } };
    }

    private void Refresh()
    {
        string? chosen = (choice.SelectedItem as SettingsExport)?.Name;
        List<SettingsExport> exports = SettingsExport.FindAll(out List<string> bad);

        choice.ItemsSource = exports;
        choice.SelectedItem = exports.FirstOrDefault(export => export.Name == chosen);
        choice.IsVisible = exports.Count > 0;
        none.IsVisible = exports.Count == 0;
        unreadable.Text = $"Damaged, or not settings exports: {string.Join(", ", bad)}";
        unreadable.IsVisible = bad.Count > 0;
        ShowChoice();
    }

    private void ShowChoice()
    {
        var export = choice.SelectedItem as SettingsExport;
        List<string> elsewhere = export?.FindCharactersElsewhere(account) ?? [];

        skipped.Text = $"Left out, since they're on another of your accounts: {string.Join(", ", elsewhere)}";
        skipped.IsVisible = elsewhere.Count > 0;
        import.IsEnabled = export != null;
    }

    private void Import()
    {
        if (choice.SelectedItem is not SettingsExport export)
            return;

        // An open game saves its own settings when it closes, which would undo the import.
        if (UpdateHelper.IsClientRunning())
        {
            ShowError(CONSTANTS.NOTICE_CLOSE_TO_IMPORT);
            return;
        }

        if (export.ImportInto(account) is { } problem)
            ShowError(problem);
        else
            Finish();
    }
}
