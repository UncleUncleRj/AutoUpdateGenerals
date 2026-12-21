using AutoUpdateGenerals.Core;

namespace AutoUpdateGenerals.Tests;

public sealed class ListProgress : IProgress<OperationProgress>
{
    public List<OperationProgress> Items { get; } = [];

    public void Report(OperationProgress value) => Items.Add(value);
}
