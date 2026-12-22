using System.IO;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.App;

/// <summary>The two game rows, and the startup that fills them in.</summary>
public sealed class MainViewModel
{
    private readonly DownloadStore _downloads;
    private readonly SettingsStore _settingsStore;
    private readonly Settings _settings = new();

    public MainViewModel(
        ReleaseFeed feed, UpdateService updates, DownloadStore downloads, SettingsStore settingsStore,
        AppUpdateViewModel appUpdate, Func<string?> pickFolder, Action<PlayTarget> startGame)
    {
        AppUpdate = appUpdate;
        _downloads = downloads;
        _settingsStore = settingsStore;
        Generals = new GameRowViewModel(GameDefinition.Generals, feed, updates, settingsStore, _settings, pickFolder, startGame);
        ZeroHour = new GameRowViewModel(GameDefinition.ZeroHour, feed, updates, settingsStore, _settings, pickFolder, startGame);
    }

    public AppUpdateViewModel AppUpdate { get; }

    public GameRowViewModel Generals { get; }

    public GameRowViewModel ZeroHour { get; }

    /// <summary>
    /// Stops running downloads and refuses new operations on both rows. Returns true while any row still has an
    /// operation to finish, in which case the window waits before closing.
    /// </summary>
    public bool BeginShutdown()
    {
        Generals.BeginShutdown();
        ZeroHour.BeginShutdown();
        AppUpdate.BeginShutdown();
        return IsAnyOperationRunning;
    }

    public bool IsAnyOperationRunning => Generals.IsOperationRunning || ZeroHour.IsOperationRunning;

    public Task WhenIdleAsync() => Task.WhenAll(Generals.WhenIdleAsync(), ZeroHour.WhenIdleAsync());

    /// <summary>
    /// Starts the app's own update check, clears leftover partial downloads, loads the settings and folders, then
    /// checks both rows at once.
    /// </summary>
    public async Task StartAsync()
    {
        _ = AppUpdate.StartAsync();
        try
        {
            var start = await Task.Run(() =>
            {
                try
                {
                    _downloads.DeletePartFiles();
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // A partial download that cannot be deleted does no harm: the next download overwrites it.
                }

                var loaded = _settingsStore.Load();
                return (
                    Loaded: loaded,
                    GeneralsFolder: StartupFolders.Resolve(loaded, GameDefinition.Generals, RegistryLocator.FindInstallFolder),
                    ZeroHourFolder: StartupFolders.Resolve(loaded, GameDefinition.ZeroHour, RegistryLocator.FindInstallFolder));
            });

            _settings.GeneralsFolder = start.Loaded.GeneralsFolder;
            _settings.ZeroHourFolder = start.Loaded.ZeroHourFolder;
            Generals.SetFolder(start.GeneralsFolder);
            ZeroHour.SetFolder(start.ZeroHourFolder);

            await Task.WhenAll(Generals.CheckAsync(force: false), ZeroHour.CheckAsync(force: false));
        }
        catch (Exception e)
        {
            Generals.ShowError(e.Message);
            ZeroHour.ShowError(e.Message);
        }
    }
}
