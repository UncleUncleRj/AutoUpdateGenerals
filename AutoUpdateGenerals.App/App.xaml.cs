using System.ComponentModel;
using System.IO;
using System.Diagnostics;
using System.Net.Http;
using System.Windows;
using AutoUpdateGenerals.Core;
using Microsoft.Win32;

namespace AutoUpdateGenerals.App;

public partial class App : Application
{
    private static readonly TimeSpan ApiTimeout = TimeSpan.FromSeconds(30);

    private HttpClient? _apiHttp;
    private HttpClient? _downloadHttp;
    private string[] _arguments = [];
    private bool _restartAfterExit;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _arguments = e.Args;

        string settingsFile = AppPaths.DefaultSettingsFile;
        int option = Array.IndexOf(e.Args, "--settings");
        if (option >= 0)
        {
            if (option + 1 >= e.Args.Length)
            {
                MessageBox.Show("--settings needs a file path.", "Generals Auto-Updater");
                Shutdown(1);
                return;
            }

            settingsFile = Path.GetFullPath(e.Args[option + 1]);
        }

        // API calls time out after 30 seconds; a download of tens of megabytes must not.
        _apiHttp = new HttpClient { Timeout = ApiTimeout };
        _downloadHttp = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };

        var gitHub = new GitHubClient(_apiHttp);
        var feed = new ReleaseFeed(gitHub);
        var store = new DownloadStore(AppPaths.DownloadsFolder);
        var recorded = new InstalledFilesStore(AppPaths.InstalledFilesFile);
        var updates = new UpdateService(
            gitHub,
            new Downloader(_downloadHttp, store),
            store,
            new Installer(),
            recorded,
            new Uninstaller(recorded),
            new SteamIntegrity(OpenAddress));

        var appUpdater = new AppUpdater(
            new AppUpdateClient(_apiHttp),
            new Downloader(_downloadHttp, new DownloadStore(AppPaths.AppUpdateFolder)),
            AppPaths.AppUpdateFolder,
            typeof(App).Assembly.GetName().Version ?? new Version(0, 0, 0),
            Environment.ProcessPath);
        var appUpdate = new AppUpdateViewModel(appUpdater, RestartAfterClose);

        var main = new MainViewModel(feed, updates, store, new SettingsStore(settingsFile), appUpdate, PickFolder, StartGame);
        var window = new MainWindow { DataContext = main };
        window.Show();
        _ = main.StartAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _apiHttp?.Dispose();
        _downloadHttp?.Dispose();
        base.OnExit(e);
        if (_restartAfterExit)
        {
            StartNewCopy();
        }
    }

    /// <summary>Closes the window the way closing it by hand does; the new exe starts once the app has exited.</summary>
    private void RestartAfterClose()
    {
        _restartAfterExit = true;
        MainWindow?.Close();
    }

    /// <summary>Starts the exe again with the same arguments. If that fails the swapped exe runs the next time the app is opened.</summary>
    private void StartNewCopy()
    {
        string? exe = Environment.ProcessPath;
        if (exe is null)
        {
            return;
        }

        var info = new ProcessStartInfo(exe) { UseShellExecute = false };
        foreach (string argument in _arguments)
        {
            info.ArgumentList.Add(argument);
        }

        try
        {
            Process.Start(info)?.Dispose();
        }
        catch (Exception e) when (e is Win32Exception or IOException or InvalidOperationException)
        {
            // Nothing more to do: the new exe is already in place.
        }
    }

    private static string? PickFolder()
    {
        var dialog = new OpenFolderDialog { Title = "Choose the game folder" };
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    private static void StartGame(PlayTarget target)
    {
        var info = new ProcessStartInfo(target.FileOrAddress) { UseShellExecute = true };
        if (target.WorkingFolder is not null)
        {
            info.WorkingDirectory = target.WorkingFolder;
        }

        Process.Start(info)?.Dispose();
    }

    private static void OpenAddress(string address) =>
        Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })?.Dispose();
}
