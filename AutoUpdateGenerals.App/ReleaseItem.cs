using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.App;

/// <summary>One entry of a row's release box.</summary>
public sealed class ReleaseItem(Release release, bool isInstalled, bool isBold)
{
    public Release Release { get; } = release;

    public string Text { get; } = isInstalled ? release.Tag + " (installed)" : release.Tag;

    public bool IsBold { get; } = isBold;

    public override string ToString() => Text;
}
