namespace AutoUpdateGenerals.Core;

public sealed class ReleaseFeed(GitHubClient client)
{
    private readonly object _gate = new();
    private Task<IReadOnlyList<Release>>? _inFlight;
    private Task<IReadOnlyList<Release>>? _last;

    public Task<IReadOnlyList<Release>> GetAsync(bool force)
    {
        TaskCompletionSource<IReadOnlyList<Release>> source;
        lock (_gate)
        {
            if (!force)
            {
                var existing = _inFlight ?? _last;
                if (existing is not null)
                {
                    return existing;
                }
            }

            source = new TaskCompletionSource<IReadOnlyList<Release>>(TaskCreationOptions.RunContinuationsAsynchronously);
            _inFlight = source.Task;
        }

        _ = RunAsync(source);
        return source.Task;
    }

    private async Task RunAsync(TaskCompletionSource<IReadOnlyList<Release>> source)
    {
        try
        {
            var result = await client.GetReleasesAsync();
            Finish(source.Task, succeeded: true);
            source.SetResult(result);
        }
        catch (Exception e)
        {
            Finish(source.Task, succeeded: false);
            source.SetException(e);
        }
    }

    private void Finish(Task<IReadOnlyList<Release>> task, bool succeeded)
    {
        lock (_gate)
        {
            if (ReferenceEquals(_inFlight, task))
            {
                _inFlight = null;
            }

            if (succeeded)
            {
                _last = task;
            }
        }
    }
}
