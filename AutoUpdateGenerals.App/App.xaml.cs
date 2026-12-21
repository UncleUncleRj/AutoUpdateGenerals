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

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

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

        var main = new MainViewModel(feed, updates, store, new SettingsStore(settingsFile), PickFolder, StartGame);
        var window = new MainWindow { DataContext = main };
        window.Show();
        _ = main.StartAsync();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _apiHttp?.Dispose();
        _downloadHttp?.Dispose();
        base.OnExit(e);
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
