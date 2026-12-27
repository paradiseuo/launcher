using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace TazUOLauncher;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <summary>Initializes launcher storage before creating the desktop window.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            PathHelper.Initialize();
            bool hadSettings = LauncherData.Load();
            OldFiles.MoveIntoSettings(LauncherData.Current, !hadSettings);
            OldFiles.DeleteLooseFiles();
            LinuxShortcut.Refresh();
            desktop.MainWindow = new MainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }
}