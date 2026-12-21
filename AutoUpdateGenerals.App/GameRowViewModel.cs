using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.App;

/// <summary>One game's row: its folder, release list, status and buttons. Properties change on the UI thread only.</summary>
public sealed class GameRowViewModel : INotifyPropertyChanged
{
    private const string CheckingText = "Checking…";

    private readonly GameDefinition _game;
    private readonly ReleaseFeed _feed;
    private readonly UpdateService _updates;
    private readonly SettingsStore _settingsStore;
    private readonly Settings _settings;
    private readonly Func<string?> _pickFolder;
    private readonly Action<PlayTarget> _startGame;

    private string? _folder;
    private InstalledBuild _installed = new(InstallKind.NotDetected);
    private IReadOnlyList<Release> _allReleases = [];
    private PlayTarget? _playTarget;
    private bool _checking = true;
    private int _generation;
    private bool _rebuilding;

    private ReleaseItem? _selectedRelease;
    private bool _isNewVersionAvailable;
    private string _installedLabel = "Not Detected";
    private bool _isDetected;
    private StatusKind _statusKind = StatusKind.Checking;
    private string _statusText = CheckingText;
    private string _actionText = UpdateRules.ButtonText(ActionKind.None);
    private bool _canAct;
    private bool _isBusy;
    private double _progress;
    private string _uninstallText = UpdateRules.UninstallButtonText(null);
    private string _folderText = "";
    private string? _folderTooltip;

    public GameRowViewModel(
        GameDefinition game, ReleaseFeed feed, UpdateService updates, SettingsStore settingsStore,
        Settings settings, Func<string?> pickFolder, Action<PlayTarget> startGame)
    {
        _game = game;
        _feed = feed;
        _updates = updates;
        _settingsStore = settingsStore;
        _settings = settings;
        _pickFolder = pickFolder;
        _startGame = startGame;

        BrowseCommand = new AsyncCommand(() => RunSafely(BrowseAsync), () => !IsBusy);
        RecheckCommand = new AsyncCommand(() => RunSafely(() => CheckAsync(force: true)), () => !IsBusy);
        ActionCommand = new AsyncCommand(() => Task.CompletedTask, () => CanAct);
        UninstallCommand = new AsyncCommand(() => Task.CompletedTask, () => CanUninstall);
        PlayCommand = new AsyncCommand(() => RunSafely(PlayAsync), () => CanPlay);

        SetFolder(_settings.FolderFor(game.Kind));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The game's name as used in automation ids: Generals or ZeroHour.</summary>
    public string AutomationPrefix => _game.Kind.ToString();

    public string GameName => _game.DisplayName;

    public string FolderText { get => _folderText; private set => Set(ref _folderText, value); }

    public string? FolderTooltip { get => _folderTooltip; private set => Set(ref _folderTooltip, value); }

    public ObservableCollection<ReleaseItem> Releases { get; } = [];

    public ReleaseItem? SelectedRelease
    {
        get => _selectedRelease;
        set
        {
            if (_rebuilding || ReferenceEquals(_selectedRelease, value))
            {
                return;
            }

            _selectedRelease = value;
            Notify();
            _ = UpdateActionAsync();
        }
    }

    public bool IsNewVersionAvailable { get => _isNewVersionAvailable; private set => Set(ref _isNewVersionAvailable, value); }

    public string InstalledLabel { get => _installedLabel; private set => Set(ref _installedLabel, value); }

    public bool IsDetected { get => _isDetected; private set { if (Set(ref _isDetected, value)) RaiseDerived(); } }

    public StatusKind StatusKind { get => _statusKind; private set => Set(ref _statusKind, value); }

    public string StatusText { get => _statusText; private set => Set(ref _statusText, value); }

    public string ActionText { get => _actionText; private set => Set(ref _actionText, value); }

    public bool CanAct { get => _canAct; private set { if (Set(ref _canAct, value)) ActionCommand.RaiseCanExecuteChanged(); } }

    public bool IsBusy { get => _isBusy; private set { if (Set(ref _isBusy, value)) RaiseDerived(); } }

    /// <summary>Fill of the release box, 0 to 1.</summary>
    public double Progress { get => _progress; private set => Set(ref _progress, value); }

    /// <summary>True when the release box can be used: a game is detected and the row is idle.</summary>
    public bool CanChoose => IsDetected && !_checking && !IsBusy;

    public AsyncCommand BrowseCommand { get; }

    public AsyncCommand RecheckCommand { get; }

    public AsyncCommand ActionCommand { get; }

    public AsyncCommand UninstallCommand { get; }

    public bool CanUninstall => !IsBusy && UpdateRules.CanUninstall(_installed);

    public string UninstallText { get => _uninstallText; private set => Set(ref _uninstallText, value); }

    public AsyncCommand PlayCommand { get; }

    public bool CanPlay => !IsBusy && _playTarget is not null;

    public string PlayText => "Play " + GameName;

    /// <summary>Sets the game folder shown in the row. Does not check it.</summary>
    internal void SetFolder(string? folder)
    {
        _folder = string.IsNullOrWhiteSpace(folder) ? null : folder;
        FolderText = _folder ?? "No folder selected";
        FolderTooltip = _folder;
    }

    internal void ShowError(string message)
    {
        _checking = false;
        SetStatus(StatusKind.Error, message);
        RaiseDerived();
    }

    /// <summary>Detects the installed build, fetches the releases and brings the whole row up to date.</summary>
    public async Task CheckAsync(bool force)
    {
        int generation = ++_generation;
        try
        {
            _checking = true;
            SetStatus(StatusKind.Checking, CheckingText);
            CanAct = false;
            RaiseDerived();

            string? folder = _folder;
            var (installed, target) = await Task.Run(() =>
            {
                var detected = InstallDetector.Detect(folder, _game);
                return (detected, GameLauncher.TargetFor(detected, folder, _game));
            });
            if (generation != _generation)
            {
                return;
            }

            _installed = installed;
            _playTarget = target;
            InstalledLabel = UpdateRules.InstalledLabel(installed, _allReleases);
            IsDetected = installed.Kind != InstallKind.NotDetected;

            IReadOnlyList<Release> fetched;
            try
            {
                fetched = await _feed.GetAsync(force);
            }
            catch (GitHubException e)
            {
                if (generation == _generation)
                {
                    _checking = false;
                    SetStatus(StatusKind.Error, e.Message);
                    RaiseDerived();
                    await UpdateActionAsync();
                }

                return;
            }

            if (generation != _generation)
            {
                return;
            }

            _allReleases = fetched;
            var forGame = UpdateRules.ForGame(fetched, _game.Kind);
            var freshness = UpdateRules.Compare(installed, forGame.FirstOrDefault());
            bool newer = freshness == Freshness.NewerAvailable;

            InstalledLabel = UpdateRules.InstalledLabel(installed, fetched);
            RebuildReleases(forGame, installed, newer);
            IsNewVersionAvailable = newer;
            _checking = false;
            (var kind, string text) = StatusFor(installed, freshness);
            SetStatus(kind, text);
            RaiseDerived();
            await UpdateActionAsync();
        }
        catch (Exception e)
        {
            if (generation == _generation)
            {
                ShowError(e.Message);
            }
        }
    }

    private static (StatusKind Kind, string Text) StatusFor(InstalledBuild installed, Freshness freshness) => freshness switch
    {
        Freshness.NotDetected => (StatusKind.NotDetected, UpdateRules.StatusText(installed, freshness)),
        Freshness.UpToDate or Freshness.NewerThanLatest => (StatusKind.UpToDate, UpdateRules.StatusText(installed, freshness)),
        Freshness.NewerAvailable => (StatusKind.NewerAvailable, UpdateRules.StatusText(installed, freshness)),
        _ => (StatusKind.Error, "No releases found."),
    };

    /// <summary>
    /// Fills the release box. The newest release is selected on first load and whenever the newest tag changed;
    /// otherwise the selected tag stays selected if it is still listed.
    /// </summary>
    private void RebuildReleases(IReadOnlyList<Release> forGame, InstalledBuild installed, bool newerAvailable)
    {
        string? previousNewest = Releases.FirstOrDefault()?.Release.Tag;
        string? selectedTag = SelectedRelease?.Release.Tag;

        _rebuilding = true;
        try
        {
            Releases.Clear();
            for (int i = 0; i < forGame.Count; i++)
            {
                Releases.Add(new ReleaseItem(forGame[i], UpdateRules.IsInstalled(installed, forGame[i]), newerAvailable && i == 0));
            }

            string? newest = forGame.FirstOrDefault()?.Tag;
            ReleaseItem? chosen = previousNewest is null || previousNewest != newest
                ? Releases.FirstOrDefault()
                : Releases.FirstOrDefault(r => r.Release.Tag == selectedTag) ?? Releases.FirstOrDefault();

            _selectedRelease = chosen;
            Notify(nameof(SelectedRelease));
        }
        finally
        {
            _rebuilding = false;
        }
    }

    /// <summary>Recomputes the action button for the selected release. The zip lookup runs off the UI thread.</summary>
    private async Task UpdateActionAsync()
    {
        try
        {
            var selected = SelectedRelease?.Release;
            var installed = _installed;
            bool zipOnDisk = selected is not null && await Task.Run(() => _updates.HasZip(selected, _game));
            if (!ReferenceEquals(selected, SelectedRelease?.Release) || !ReferenceEquals(installed, _installed))
            {
                return;
            }

            var action = UpdateRules.ActionFor(installed, selected, zipOnDisk);
            ActionText = UpdateRules.ButtonText(action);
            CanAct = action != ActionKind.None && !IsBusy && !_checking;
        }
        catch (Exception e)
        {
            ShowError(e.Message);
        }
    }

    private async Task BrowseAsync()
    {
        string? chosen = _pickFolder();
        if (string.IsNullOrWhiteSpace(chosen))
        {
            return;
        }

        SetFolder(chosen);
        _settings.SetFolder(_game.Kind, chosen);

        string? saveError = null;
        try
        {
            await Task.Run(() =>
            {
                lock (_settings)
                {
                    _settingsStore.Save(_settings);
                }
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            saveError = "Could not save the folder: " + e.Message;
        }

        await CheckAsync(force: false);
        if (saveError is not null)
        {
            ShowError(saveError);
        }
    }

    private Task PlayAsync()
    {
        var target = _playTarget;
        if (target is null)
        {
            return Task.CompletedTask;
        }

        try
        {
            _startGame(target);
        }
        catch (Exception)
        {
            SetStatus(StatusKind.Error, "Could not start the game.");
        }

        return Task.CompletedTask;
    }

    private async Task RunSafely(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception e)
        {
            ShowError(e.Message);
        }
    }

    private void SetStatus(StatusKind kind, string text)
    {
        StatusKind = kind;
        StatusText = text;
    }

    /// <summary>Re-reads every property and command state that depends on the row's detection and busy state.</summary>
    private void RaiseDerived()
    {
        Notify(nameof(CanChoose));
        Notify(nameof(CanUninstall));
        Notify(nameof(CanPlay));
        BrowseCommand.RaiseCanExecuteChanged();
        RecheckCommand.RaiseCanExecuteChanged();
        UninstallCommand.RaiseCanExecuteChanged();
        PlayCommand.RaiseCanExecuteChanged();
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        Notify(name);
        return true;
    }

    private void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
