using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;

namespace TazUOLauncher;

/// <summary>
/// Takes over the launcher until Ultima Online's files are found, with the steps to install and patch them. It keeps
/// looking on its own, so finishing the steps is enough.
/// </summary>
public sealed class UltimaSetupView : UserControl
{
    // In a step, [square brackets] mark something to click or type, and {0} and {1} are the two links.
    private static readonly string[] windowsSteps =
    [
        "Download the {0} (18 MB), or find it on the {1}.",
        "Run it, and install Ultima Online anywhere you like.",
        "Open Ultima Online. It patches itself (2.6 GB). Close it when it finishes."
    ];

    private static readonly string[] linuxSteps =
    [
        "Download the {0} (18 MB), or find it on the {1}.",
        "In Steam, open [Games], then [Add a Non-Steam Game to My Library], and choose the installer.",
        "Right-click it in your library, open [Properties], then [Compatibility], and ensure Proton is on.",
        "Press [Play], and install it anywhere on the [Z:] drive, which is where your own folders are.",
        "In [Properties], then [Shortcut], change the target to [UO.exe] in the folder you installed to.",
        "Press [Play] again. It patches itself (2.6 GB). Close it when it finishes."
    ];

    private readonly StackPanel steps = new() { Spacing = 14 };
    private readonly TextBlock status = Ui.Line(CONSTANTS.UO_SEARCHING, Ui.Warning);
    private readonly Button useAnyway;
    private readonly Button windows;
    private readonly Button linux;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(4) };
    private bool isLooking;
    private string? unpatched;

    /// <summary>A message about a folder the player chose, which the next look doesn't replace.</summary>
    private string? answer;

    /// <summary>Raised once a folder is found and saved.</summary>
    public event Action? Done;

    public UltimaSetupView()
    {
        windows = Ui.Button("Windows", () => ShowSteps(false));
        linux = Ui.Button("Linux", () => ShowSteps(true));
        windows.Width = linux.Width = 110;
        useAnyway = Ui.Button("Use It Anyway", () => Accept(unpatched!, true));
        useAnyway.IsVisible = false;
        useAnyway.Margin = new Thickness(0, 0, 8, 0);
        status.VerticalAlignment = VerticalAlignment.Center;

        var toggle = new Border
        {
            Background = Ui.Panel,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 14, 0, 20),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 3, Children = { windows, linux } }
        };

        Button choose = Ui.Button("Choose Folder", Choose);
        var foot = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Children = { status, useAnyway, choose } };
        Grid.SetColumn(useAnyway, 1);
        Grid.SetColumn(choose, 2);
        status.Margin = new Thickness(0, 0, 12, 0);

        var bar = new Border { Background = Ui.Panel, CornerRadius = new CornerRadius(5), Padding = new Thickness(12, 10), Child = foot };
        DockPanel.SetDock(bar, Dock.Bottom);

        Content = new DockPanel
        {
            Margin = new Thickness(34, 26),
            Children =
            {
                bar,
                new StackPanel
                {
                    Children =
                    {
                        Ui.Heading("Install Ultima Online"),
                        Ui.Line("Paradise needs the official game files. This screen goes away once they're found."),
                        toggle,
                        steps
                    }
                }
            }
        };

        ShowSteps(PlatformHelper.IsLinux);
        timer.Tick += (_, _) => Look();
    }

    /// <summary>Starts looking for the files.</summary>
    /// <param name="lostFolder">The folder they were in until now, or empty on a first start.</param>
    public void Start(string lostFolder)
    {
        answer = lostFolder.Length > 0 ? string.Format(CONSTANTS.UO_LOST, lostFolder) : null;
        status.Text = answer ?? CONSTANTS.UO_SEARCHING;
        timer.Start();
        Look();
    }

    internal void ShowSteps(bool isLinux)
    {
        windows.Classes.Set("primary", !isLinux);
        linux.Classes.Set("primary", isLinux);
        steps.Children.Clear();

        foreach (string step in isLinux ? linuxSteps : windowsSteps)
            steps.Children.Add(BuildStep(steps.Children.Count + 1, step));
    }

    /// <summary>Shows a state without looking for it, for the screen check.</summary>
    internal void ShowUnpatched(string folder)
    {
        timer.Stop();
        unpatched = folder;
        status.Text = string.Format(CONSTANTS.UO_UNPATCHED, folder);
        useAnyway.IsVisible = true;
    }

    private async void Look()
    {
        if (isLooking)
            return;

        isLooking = true;

        try
        {
            (string? folder, UltimaState state) = await Task.Run(() => UltimaFolder.Find(OldFiles.UltimaFolders()));

            // The player may have chosen a folder in the meantime.
            if (!timer.IsEnabled)
                return;

            if (state == UltimaState.Ready)
                Accept(folder!, false);
            else if (state == UltimaState.Unpatched)
            {
                unpatched = folder;
                status.Text = answer ?? string.Format(CONSTANTS.UO_UNPATCHED, folder);
                useAnyway.IsVisible = UltimaFolder.IsUsable(folder);
            }
            else if (unpatched == null)
                status.Text = answer ?? CONSTANTS.UO_SEARCHING;
        }
        finally
        {
            isLooking = false;
        }
    }

    private async void Choose()
    {
        if (TopLevel.GetTopLevel(this) is not Window window)
            return;

        string folder = await Utility.OpenFolderDialog(window, "Choose your Ultima Online folder");

        if (folder.Length == 0)
            return;

        switch (UltimaFolder.Check(folder))
        {
            case UltimaState.Ready:
                Accept(folder, false);
                break;
            case UltimaState.Unpatched:
                unpatched = folder;
                status.Text = answer = string.Format(CONSTANTS.UO_UNPATCHED, folder);
                useAnyway.IsVisible = UltimaFolder.IsUsable(folder);
                break;
            default:
                status.Text = answer = CONSTANTS.UO_WRONG_FOLDER;
                break;
        }
    }

    private void Accept(string folder, bool isTrusted)
    {
        timer.Stop();
        answer = unpatched = null;
        useAnyway.IsVisible = false;
        LauncherData.Current.SetUltimaFolder(folder, isTrusted);
        Done?.Invoke();
    }

    private static Control BuildStep(int number, string step)
    {
        var badge = new Border
        {
            Width = 27,
            Height = 27,
            CornerRadius = new CornerRadius(14),
            Background = Ui.Panel,
            VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock
            {
                Text = number.ToString(),
                FontWeight = FontWeight.Bold,
                Foreground = Ui.Blue,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };

        var text = new TextBlock { FontSize = 15, Foreground = Ui.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 3, 0, 0) };
        text.Inlines!.AddRange(ReadStep(step));
        Grid.SetColumn(text, 1);

        return new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Children = { badge, text } };
    }

    /// <summary>Splits a step into plain words, things to click, and links.</summary>
    private static IEnumerable<Inline> ReadStep(string step)
    {
        foreach (string part in System.Text.RegularExpressions.Regex.Split(step, @"(\[[^\]]+\]|\{\d\})"))
        {
            if (part.Length == 0)
                continue;

            yield return part[0] switch
            {
                '[' => new Run(part[1..^1]) { FontWeight = FontWeight.Bold, Foreground = Ui.Blue },
                '{' => new InlineUIContainer(part[1] == '0'
                    ? StepLink("Ultima Online installer", CONSTANTS.UO_INSTALLER_URL)
                    : StepLink("official page", CONSTANTS.UO_DOWNLOAD_PAGE_URL)) { BaselineAlignment = BaselineAlignment.Bottom },
                _ => new Run(part)
            };
        }
    }

    private static TextBlock StepLink(string text, string url)
    {
        TextBlock link = Ui.WebLink(text, url);
        link.FontSize = 15;
        return link;
    }
}
