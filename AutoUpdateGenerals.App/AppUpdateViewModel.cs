using System.ComponentModel;
using System.Runtime.CompilerServices;
using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.App;

/// <summary>
/// The update strip: checks for a newer release of the app itself, downloads it, and swaps it in on request.
/// Properties change on the UI thread only; disk and network work runs on background threads.
/// </summary>
public sealed class AppUpdateViewModel : INotifyPropertyChanged
{
    private readonly AppUpdater _updater;
    private readonly Action _restart;
    private readonly CancellationTokenSource _cancel = new();

    private AppUpdateState _state = AppUpdateState.Hidden;
    private AppRelease? _release;
    private string? _downloadedPath;
    private bool _shuttingDown;

    private bool _isVisible;
    private string _text = "";
    private bool _isAlarm;
    private bool _isGaugeVisible;
    private double _progress;
    private bool _isSpinning;

    /// <param name="updater">Does the check, the download and the file swap.</param>
    /// <param name="restart">Closes the window and starts the new exe once it has closed.</param>
    public AppUpdateViewModel(AppUpdater updater, Action restart)
    {
        _updater = updater;
        _restart = restart;
        ApplyCommand = new AsyncCommand(ApplyAsync, () => CanClickApply(_state));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsVisible { get => _isVisible; private set => Set(ref _isVisible, value); }

    public string Text { get => _text; private set => Set(ref _text, value); }

    public bool IsAlarm { get => _isAlarm; private set => Set(ref _isAlarm, value); }

    public bool IsGaugeVisible { get => _isGaugeVisible; private set => Set(ref _isGaugeVisible, value); }

    /// <summary>Fill of the gauge, 0 to 1.</summary>
    public double Progress { get => _progress; private set => Set(ref _progress, value); }

    /// <summary>True while the button waits for the download or for the swap.</summary>
    public bool IsSpinning { get => _isSpinning; private set => Set(ref _isSpinning, value); }

    public AsyncCommand ApplyCommand { get; }

    /// <summary>Cleans up after an earlier update, checks for a newer release and, if there is one, downloads it.</summary>
    public async Task StartAsync()
    {
        CancellationToken token = _cancel.Token;
        try
        {
            AppRelease? release = await Task.Run(async () =>
            {
                if (AppUpdateRules.IsPublishedExe(_updater.ExePath))
                {
                    _ = ExeSwapper.CleanUpOldAsync(_updater.ExePath!, TimeSpan.FromSeconds(5), token);
                }

                _updater.CleanUpDownloads();
                return await _updater.CheckAsync(token);
            }, token);

            if (release is null || _shuttingDown)
            {
                return;
            }

            _release = release;
            SetState(AppUpdateState.Downloading);

            var progress = new Progress<OperationProgress>(p =>
            {
                if (_state is AppUpdateState.Downloading or AppUpdateState.WaitingToApply)
                {
                    Progress = p.Fraction;
                }
            });

            string path;
            try
            {
                path = await Task.Run(() => _updater.DownloadAsync(release, progress, token), token);
            }
            catch (DownloadException)
            {
                SetState(AppUpdateState.DownloadFailed);
                return;
            }

            _downloadedPath = path;
            Progress = 1;
            if (_state == AppUpdateState.WaitingToApply)
            {
                await ApplyDownloadedAsync();
            }
            else
            {
                SetState(AppUpdateState.Ready);
            }
        }
        catch (OperationCanceledException)
        {
            // The window closed while checking or downloading; the partial file is removed at the next start.
        }
    }

    /// <summary>Cancels a running check or download.</summary>
    public void BeginShutdown()
    {
        _shuttingDown = true;
        _cancel.Cancel();
    }

    private Task ApplyAsync()
    {
        switch (_state)
        {
            case AppUpdateState.Downloading:
                SetState(AppUpdateState.WaitingToApply);
                return Task.CompletedTask;
            case AppUpdateState.Ready:
            case AppUpdateState.ApplyFailed:
                return ApplyDownloadedAsync();
            default:
                return Task.CompletedTask;
        }
    }

    private async Task ApplyDownloadedAsync()
    {
        if (_release is null || _downloadedPath is null || _shuttingDown)
        {
            return;
        }

        SetState(AppUpdateState.Applying);
        try
        {
            await Task.Run(() => _updater.ApplyAsync(_release, _downloadedPath));
        }
        catch (AppUpdateException e)
        {
            SetState(AppUpdateState.ApplyFailed, e.Message);
            return;
        }

        _restart();
    }

    private static bool CanClickApply(AppUpdateState state) =>
        state is AppUpdateState.Downloading or AppUpdateState.WaitingToApply
            or AppUpdateState.Ready or AppUpdateState.ApplyFailed;

    private void SetState(AppUpdateState state, string? error = null)
    {
        _state = state;
        Version version = _release?.Version ?? _updater.Running;
        Text = AppUpdateRules.StatusText(state, version, error);
        IsVisible = state != AppUpdateState.Hidden;
        IsAlarm = AppUpdateRules.IsAlarm(state);
        IsGaugeVisible = AppUpdateRules.ShowsGauge(state);
        IsSpinning = AppUpdateRules.ShowsSpinner(state);
        if (state is AppUpdateState.Ready or AppUpdateState.Applying or AppUpdateState.ApplyFailed)
        {
            Progress = 1;
        }

        ApplyCommand.RaiseCanExecuteChanged();
    }

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        return true;
    }
}
