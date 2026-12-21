namespace AutoUpdateGenerals.Core;

/// <summary>Composes download, install, verify, re-install and uninstall into single operations.</summary>
public sealed class UpdateService(
    GitHubClient gitHub,
    Downloader downloader,
    DownloadStore store,
    Installer installer,
    InstalledFilesStore recorded,
    Uninstaller uninstaller,
    SteamIntegrity steam)
{
    public bool HasZip(Release release, GameDefinition game) =>
        release.AssetFor(game.Kind) is { } asset && store.HasZip(release.Tag, asset);

    public async Task DownloadAsync(
        Release release, GameDefinition game, IProgress<OperationProgress>? progress, CancellationToken ct)
    {
        var asset = RequireAsset(release, game);
        await downloader.DownloadAsync(release.Tag, asset, progress, ct);
    }

    public async Task<InstallOutcome> InstallAsync(
        Release release, GameDefinition game, string gameFolder, IProgress<OperationProgress>? progress)
    {
        var asset = RequireAsset(release, game);
        string expectedHash = release.CommitHash ?? await gitHub.GetCommitHashAsync(release.Tag);

        var names = await installer.InstallAsync(store.ZipPath(release.Tag, asset), asset, gameFolder, game, progress);
        recorded.Add(gameFolder, names);

        var detected = InstallDetector.Detect(gameFolder, game);
        bool verified = string.Equals(detected.Commit?.Hash, expectedHash, StringComparison.OrdinalIgnoreCase);

        if (verified)
        {
            DeleteZip(release.Tag, asset);
        }

        return new InstallOutcome(detected, verified);
    }

    /// <summary>Downloads (unless the zip is on disk) then installs. <paramref name="ct"/> cancels only the download.</summary>
    public async Task<InstallOutcome> ReinstallAsync(
        Release release, GameDefinition game, string gameFolder,
        IProgress<OperationProgress>? progress, CancellationToken ct)
    {
        await DownloadAsync(release, game, progress, ct);
        return await InstallAsync(release, game, gameFolder, progress);
    }

    public async Task<UninstallOutcome> UninstallAsync(GameDefinition game, string gameFolder)
    {
        await Task.Run(() => uninstaller.Uninstall(gameFolder, game));
        var detected = InstallDetector.Detect(gameFolder, game);
        bool verified = detected.Kind == InstallKind.Vanilla;
        return new UninstallOutcome(detected, verified, verified ? steam.Verify(gameFolder) : null);
    }

    /// <summary>The install is already verified, so a zip that cannot be removed is only left behind.</summary>
    private void DeleteZip(string tag, ReleaseAsset asset)
    {
        try
        {
            store.Delete(tag, asset);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static ReleaseAsset RequireAsset(Release release, GameDefinition game) =>
        release.AssetFor(game.Kind)
        ?? throw new InvalidOperationException($"Release {release.Tag} has no download for {game.DisplayName}.");
}
