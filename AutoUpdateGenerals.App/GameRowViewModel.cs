using System.Diagnostics;
using System.IO;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.App;

/// <summary>
/// One game's row: its folder, release list, status and buttons. Properties change on the UI thread only;
/// disk and network work runs on background threads and reports back through awaits and <see cref="Progress{T}"/>.
/// </summary>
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
    private string? _detectedFolder;
    private ActionKind _action = ActionKind.None;
    private Release? _actionRelease;
    private string? _actionFolder;
    private InstalledBuild? _actionInstalled;
    private bool _shuttingDown;
    private bool _checking = true;
    private int _generation;
    private int _activeChecks;
    private bool _rebuilding;

    private CancellationTokenSource? _operationCancel;
    private Task? _operation;
    private int _operationId;
    private OperationPhase _phase;
    private int _lastPercent;
    private CancellationTokenSource? _countdown;
    private long _countdownStart;
    private string? _readyTag;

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
        ActionCommand = new AsyncCommand(ActionAsync, () => CanAct);
        UninstallCommand = new AsyncCommand(UninstallClickedAsync, () => CanUninstall);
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
            CanAct = false;
            _ = UpdateActionAsync();
        }
    }

    public bool IsNewVersionAvailable { get => _isNewVersionAvailable; private set => Set(ref _isNewVersionAvailable, value); }

    public string InstalledLabel { get => _installedLabel; private set => Set(ref _installedLabel, value); }

    public bool IsDetected { get => _isDetected; private set { if (Set(ref _isDetected, value)) RaiseDerived(); } }

    public StatusKind StatusKind { get => _statusKind; private set => Set(ref _statusKind, value); }

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (Set(ref _statusText, value))
            {
                Notify(nameof(StatusTooltip));
            }
        }
    }

    /// <summary>The full status text, for when the row is too narrow to show it; null when there is none.</summary>
    public string? StatusTooltip => string.IsNullOrEmpty(_statusText) ? null : _statusText;

    public string ActionText { get => _actionText; private set => Set(ref _actionText, value); }

    public bool CanAct { get => _canAct; private set { if (Set(ref _canAct, value)) ActionCommand.RaiseCanExecuteChanged(); } }

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (Set(ref _isBusy, value))
            {
                if (value)
                {
                    EndCountdown();
                }

                RaiseDerived();
            }
        }
    }

    /// <summary>Fill of the release box, 0 to 1. Zero unless a download or install is running.</summary>
    public double Progress { get => _progress; private set => Set(ref _progress, value); }

    /// <summary>True when the release box can be used: a game is detected and the row is idle.</summary>
    public bool CanChoose => IsDetected && !_checking && !IsBusy;

    /// <summary>True while a download, install or uninstall is running.</summary>
    public bool IsOperationRunning => _operation is not null;

    public AsyncCommand BrowseCommand { get; }

    public AsyncCommand RecheckCommand { get; }

    public AsyncCommand ActionCommand { get; }

    public AsyncCommand UninstallCommand { get; }

    /// <summary>
    /// True when an action may start: the row is idle, and the folder and release it would act on are the ones the
    /// shown action was worked out for.
    /// </summary>
    private bool ActionAllowed =>
        IdleAndDetected
        && _action != ActionKind.None
        && _actionFolder == _folder
        && ReferenceEquals(_actionInstalled, _installed)
        && SelectedRelease?.Release is { } selected
        && ReferenceEquals(selected, _actionRelease);

    /// <summary>True when the row is idle and the build it shows was detected in the folder it shows.</summary>
    private bool IdleAndDetected =>
        !IsBusy && !_checking && !_shuttingDown && _folder is not null && _folder == _detectedFolder;

    public bool CanUninstall => IdleAndDetected && UpdateRules.CanUninstall(_installed);

    public string UninstallText
    {
        get => _uninstallText;
        private set
        {
            if (Set(ref _uninstallText, value))
            {
                Notify(nameof(IsConfirmingUninstall));
            }
        }
    }

    /// <summary>True while the Uninstall button waits for its confirming click.</summary>
    public bool IsConfirmingUninstall => _countdown is not null;

    public AsyncCommand PlayCommand { get; }

    public bool CanPlay => IdleAndDetected && _playTarget is not null;

    public string PlayText => "Play " + GameName;

    /// <summary>Sets the game folder shown in the row. Does not check it.</summary>
    internal void SetFolder(string? folder)
    {
        EndCountdown();
        _folder = string.IsNullOrWhiteSpace(folder) ? null : folder;
        CanAct = false;
        RaiseDerived();
        FolderText = _folder ?? "No folder selected";
        FolderTooltip = _folder;
    }

    /// <summary>Shows an error in the status. A check that is still running keeps the row locked until it ends.</summary>
    internal void ShowError(string message)
    {
        if (_activeChecks == 0)
        {
            _checking = false;
        }

        SetStatus(StatusKind.Error, message);
        RaiseDerived();
    }

    /// <summary>
    /// Stops a running download (it deletes its partial file as it ends) and refuses every new operation from now on.
    /// </summary>
    internal void BeginShutdown()
    {
        _shuttingDown = true;
        EndCountdown();
        CanAct = false;
        RaiseDerived();
        _operationCancel?.Cancel();
    }

    /// <summary>Completes when no download, install or uninstall is running.</summary>
    internal Task WhenIdleAsync() => _operation ?? Task.CompletedTask;

    /// <summary>Detects the installed build, fetches the releases and brings the whole row up to date.</summary>
    public async Task CheckAsync(bool force)
    {
        int generation = ++_generation;
        _activeChecks++;
        try
        {
            EndCountdown();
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
            _detectedFolder = folder;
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
                    // The previous list stays, but its marks and the new-version line follow this folder's build.
                    ApplyReleases(installed);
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
            var freshness = ApplyReleases(installed);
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
                _checking = false;
                ShowError(e.Message);
            }
        }
        finally
        {
            _activeChecks--;
        }
    }

    private static (StatusKind Kind, string Text) StatusFor(InstalledBuild installed, Freshness freshness)
    {
        var kind = freshness switch
        {
            Freshness.NotDetected => StatusKind.NotDetected,
            Freshness.UpToDate or Freshness.NewerThanLatest => StatusKind.UpToDate,
            Freshness.NewerAvailable => StatusKind.NewerAvailable,
            _ => StatusKind.Error,
        };
        return (kind, UpdateRules.StatusText(installed, freshness));
    }

    /// <summary>
    /// Shows <paramref name="installed"/> against the releases already fetched: the detected label, the release
    /// box marks and the new-version line. Returns how the build compares with the newest release.
    /// </summary>
    private Freshness ApplyReleases(InstalledBuild installed)
    {
        var forGame = UpdateRules.ForGame(_allReleases, _game.Kind);
        var freshness = UpdateRules.Compare(installed, forGame.FirstOrDefault());
        bool newer = freshness == Freshness.NewerAvailable;

        InstalledLabel = UpdateRules.InstalledLabel(installed, _allReleases);
        RebuildReleases(forGame, installed, newer);
        IsNewVersionAvailable = newer;
        return freshness;
    }

    /// <summary>
    /// Fills the release box and selects the release <see cref="UpdateRules.ChooseTag"/> picks.
    /// </summary>
    private void RebuildReleases(IReadOnlyList<Release> forGame, InstalledBuild installed, bool newerAvailable)
    {
        var previousTags = Releases.Select(r => r.Release.Tag).ToList();
        string? selectedTag = SelectedRelease?.Release.Tag;

        _rebuilding = true;
        try
        {
            Releases.Clear();
            for (int i = 0; i < forGame.Count; i++)
            {
                Releases.Add(new ReleaseItem(forGame[i], UpdateRules.IsInstalled(installed, forGame[i]), newerAvailable && i == 0));
            }

            string? chosenTag = UpdateRules.ChooseTag([.. forGame.Select(r => r.Tag)], previousTags, selectedTag);
            _selectedRelease = Releases.FirstOrDefault(r => r.Release.Tag == chosenTag);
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
            string? folder = _folder;
            bool zipOnDisk = selected is not null && await Task.Run(() => _updates.HasZip(selected, _game));
            if (!ReferenceEquals(selected, SelectedRelease?.Release)
                || !ReferenceEquals(installed, _installed)
                || folder != _folder)
            {
                return;
            }

            _action = UpdateRules.ActionFor(installed, selected, zipOnDisk);
            _actionRelease = selected;
            _actionFolder = folder;
            _actionInstalled = installed;
            ActionText = UpdateRules.ButtonText(_action);
            CanAct = ActionAllowed;
            RaiseDerived();

            if (_readyTag is not null && !IsBusy && !UpdateRules.ShowsReadyToInstall(_readyTag, selected?.Tag, _action))
            {
                ShowIdleStatus();
            }
        }
        catch (Exception e)
        {
            ShowError(e.Message);
        }
    }

    /// <summary>Runs what the action button offers for the selected release.</summary>
    private async Task ActionAsync()
    {
        if (!ActionAllowed)
        {
            return;
        }

        var release = SelectedRelease!.Release;
        string folder = _folder!;
        var action = _action;

        var firstPhase = action == ActionKind.Install ? OperationPhase.Installing : OperationPhase.Downloading;
        var token = BeginOperation(firstPhase, UpdateRules.ProgressText(new OperationProgress(firstPhase, 0)), out int id, out var finished);
        var progress = new Progress<OperationProgress>(p => OnProgress(id, p));
        try
        {
            switch (action)
            {
                case ActionKind.Download:
                    await Task.Run(() => _updates.DownloadAsync(release, _game, progress, token));
                    SetStatus(StatusKind.Ready, UpdateRules.ReadyToInstallText);
                    _readyTag = release.Tag;
                    break;
                case ActionKind.Install:
                    await ShowInstallOutcomeAsync(await Task.Run(() => _updates.InstallAsync(release, _game, folder, progress)), folder);
                    break;
                default:
                    await ShowInstallOutcomeAsync(await Task.Run(() => _updates.ReinstallAsync(release, _game, folder, progress, token)), folder);
                    break;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            ShowIdleStatus();
        }
        catch (Exception e)
        {
            if (action == ActionKind.Download)
            {
                SetStatus(StatusKind.Error, e.Message);
            }
            else
            {
                await ShowErrorAfterDetectingAsync(folder, e.Message);
            }
        }
        finally
        {
            await EndOperationAsync(finished);
        }
    }

    /// <summary>
    /// After a failed install or uninstall the folder may have changed, so the row is refreshed from a fresh
    /// detection (no GitHub fetch) before the error is shown.
    /// </summary>
    private async Task ShowErrorAfterDetectingAsync(string folder, string message)
    {
        try
        {
            var detected = await Task.Run(() => InstallDetector.Detect(folder, _game));
            await ShowDetectedAsync(detected, folder);
        }
        catch (Exception)
        {
            // The error below is still shown; the next check reads the folder again.
        }

        SetStatus(StatusKind.Error, message);
    }

    private async Task ShowInstallOutcomeAsync(InstallOutcome outcome, string folder)
    {
        var freshness = await ShowDetectedAsync(outcome.Detected, folder);
        (string text, bool isError) = UpdateRules.InstallStatus(outcome, freshness);
        SetStatus(isError ? StatusKind.Error : StatusFor(outcome.Detected, freshness).Kind, text);
    }

    /// <summary>Refreshes the label, release box marks, new-version line and Play target from a fresh detection.</summary>
    private async Task<Freshness> ShowDetectedAsync(InstalledBuild detected, string folder)
    {
        var target = await Task.Run(() => GameLauncher.TargetFor(detected, folder, _game));
        _installed = detected;
        _detectedFolder = folder;
        _playTarget = target;
        IsDetected = detected.Kind != InstallKind.NotDetected;
        return ApplyReleases(detected);
    }

    /// <summary>Shows the status the row has when nothing is running, as after a check.</summary>
    private void ShowIdleStatus()
    {
        var newest = UpdateRules.ForGame(_allReleases, _game.Kind).FirstOrDefault();
        (var kind, string text) = StatusFor(_installed, UpdateRules.Compare(_installed, newest));
        SetStatus(kind, text);
    }

    /// <summary>Locks the row and returns the token that cancels its download. <paramref name="finished"/> completes in <see cref="EndOperationAsync"/>.</summary>
    private CancellationToken BeginOperation(OperationPhase phase, string statusText, out int id, out TaskCompletionSource finished)
    {
        EndCountdown();
        _operationCancel = new CancellationTokenSource();
        id = ++_operationId;
        _phase = phase;
        _lastPercent = 0;
        finished = new TaskCompletionSource();
        _operation = finished.Task;

        CanAct = false;
        Progress = 0;
        IsBusy = true;
        SetStatus(StatusKind.Working, statusText);
        return _operationCancel.Token;
    }

    private async Task EndOperationAsync(TaskCompletionSource finished)
    {
        _operationId++;
        _operationCancel?.Dispose();
        _operationCancel = null;
        Progress = 0;
        IsBusy = false;
        await UpdateActionAsync();
        _operation = null;
        finished.SetResult();
    }

    /// <summary>Shows a progress report. Reports from an operation that has ended, or repeating the same percent, are ignored.</summary>
    private void OnProgress(int id, OperationProgress report)
    {
        if (id != _operationId || !IsBusy)
        {
            return;
        }

        int percent = UpdateRules.ProgressPercent(report.Fraction);
        if (report.Phase != _phase)
        {
            _phase = report.Phase;
            _lastPercent = -1;
        }

        if (percent == _lastPercent)
        {
            return;
        }

        _lastPercent = percent;
        Progress = percent / 100.0;
        SetStatus(StatusKind.Working, UpdateRules.ProgressText(report));
    }

    /// <summary>The first click starts the countdown; a click while it runs confirms.</summary>
    private async Task UninstallClickedAsync()
    {
        if (!CanUninstall)
        {
            return;
        }

        if (_countdown is null)
        {
            _countdownStart = Stopwatch.GetTimestamp();
            _ = CountDownAsync();
            return;
        }

        if (!UpdateRules.IsConfirmingClick(Stopwatch.GetElapsedTime(_countdownStart)))
        {
            return;
        }

        EndCountdown();
        await UninstallAsync();
    }

    private async Task CountDownAsync()
    {
        var countdown = new CancellationTokenSource();
        _countdown = countdown;
        try
        {
            for (int seconds = 3; seconds >= 1; seconds--)
            {
                UninstallText = UpdateRules.UninstallButtonText(seconds);
                await Task.Delay(TimeSpan.FromSeconds(1), countdown.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // Ended by a confirm, a check, a folder change or a running operation, which reset the button.
        }
        finally
        {
            if (ReferenceEquals(_countdown, countdown))
            {
                _countdown = null;
                UninstallText = UpdateRules.UninstallButtonText(null);
            }

            countdown.Dispose();
        }
    }

    /// <summary>Stops the countdown, if any, and puts the button text back.</summary>
    private void EndCountdown()
    {
        if (_countdown is { } countdown)
        {
            _countdown = null;
            countdown.Cancel();
            UninstallText = UpdateRules.UninstallButtonText(null);
        }
    }

    private async Task UninstallAsync()
    {
        if (!CanUninstall)
        {
            return;
        }

        string folder = _folder!;
        BeginOperation(OperationPhase.Installing, "Uninstalling…", out _, out var finished);
        try
        {
            var outcome = await Task.Run(() => _updates.UninstallAsync(_game, folder));
            await ShowDetectedAsync(outcome.Detected, folder);
            (string text, bool isError) = UpdateRules.UninstallStatus(outcome);
            SetStatus(isError ? StatusKind.Error : StatusKind.Ready, text);
        }
        catch (Exception e)
        {
            await ShowErrorAfterDetectingAsync(folder, e.Message);
        }
        finally
        {
            await EndOperationAsync(finished);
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

    private async Task PlayAsync()
    {
        var target = _playTarget;
        if (target is null || !CanPlay)
        {
            return;
        }

        try
        {
            await Task.Run(() => _startGame(target));
        }
        catch (Exception)
        {
            SetStatus(StatusKind.Error, "Could not start the game.");
        }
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
        _readyTag = null;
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
