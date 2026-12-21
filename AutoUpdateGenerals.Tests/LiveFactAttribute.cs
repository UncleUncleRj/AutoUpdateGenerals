namespace AutoUpdateGenerals.Tests;

/// <summary>A fact that runs only when the environment variable AUG_LIVE is 1.</summary>
public sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("AUG_LIVE") != "1")
        {
            Skip = "Set AUG_LIVE=1 to run tests that use the network.";
        }
    }
}
