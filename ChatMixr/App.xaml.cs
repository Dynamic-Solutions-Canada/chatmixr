using System.IO;
using ChatMixr.Classes;
using ChatMixr.Services;
using Microsoft.UI.Xaml;
using WinUIAppKit;
using WinUIAppKit.Hosting;
using WinUIAppKit.Localization;
using WinUIAppKit.Logging;

namespace ChatMixr;

/// <summary>
/// Application entry point (WinUI 3). The app is resident: <see cref="MainWindow"/> is a hidden host
/// that owns the tray icon, the mix engine and the tray flyout; the main window is a single instance
/// opened through <see cref="MixerWindow"/>'s static Show methods.
/// </summary>
public partial class App : Application
{
    /// <summary>App icon (.ico) for window title bars and the taskbar.</summary>
    public static string IconPath => Path.Combine(AppContext.BaseDirectory, "Resources", "ChatMixr.ico");

    /// <summary>256 px PNG of the app icon for in-app images (.ico frames get stretched).</summary>
    public static string IconPngPath => Path.Combine(AppContext.BaseDirectory, "Resources", "ChatMixr.png");

    public App()
    {
        // The shared NLog config writes to %AppData%\<data folder>; name it before anything logs.
        AppLogging.UseDataFolder(SettingsManager.DataFolderName);
        InitializeComponent();
    }

    /// <summary>
    /// Starts the app through the kit's <see cref="AppBootstrap"/>: crash logging first (LOG-7), then
    /// <see cref="ClaimInstanceAndRestoreSettings"/>, then the hidden host window.
    /// </summary>
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _host = AppBootstrap.Launch(this, ClaimInstanceAndRestoreSettings, () => new MainWindow());
    }

    /// <summary>
    /// The settings step of the launch. The single instance is claimed first, so a second launch asks
    /// the running copy to show itself and exits without touching the settings file (the store writes
    /// the file it loads). Then the capture demo is decided, once, before the host window creates the
    /// mix engine that reads the devices (<see cref="DemoHardware"/>).
    /// </summary>
    private static void ClaimInstanceAndRestoreSettings()
    {
        if (!MainWindow.ClaimSingleInstance())
        {
            SingleInstance.ExitThisLaunch();
        }

        SettingsManager.Restore();
        UiText.Configure(typeof(App).Assembly, "ChatMixr.Localization.", AppLanguages.Supported, SettingsManager.Current.Language);
        DemoHardware.Load(SettingsManager.DataFolderName);
    }

    private Window? _host;
}
