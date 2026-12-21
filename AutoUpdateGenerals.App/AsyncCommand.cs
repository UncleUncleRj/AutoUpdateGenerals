using System.Windows.Input;

namespace AutoUpdateGenerals.App;

/// <summary>A command that runs an async action. A click while the action is still running is ignored.</summary>
public sealed class AsyncCommand(Func<Task> run, Func<bool> canRun) : ICommand
{
    private bool _running;

    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => !_running && canRun();

    /// <summary>The action must handle its own exceptions: nothing awaits this method.</summary>
    public async void Execute(object? parameter)
    {
        if (!CanExecute(parameter))
        {
            return;
        }

        _running = true;
        RaiseCanExecuteChanged();
        try
        {
            await run();
        }
        finally
        {
            _running = false;
            RaiseCanExecuteChanged();
        }
    }

    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
