namespace AutoUpdateGenerals.Core;

/// <summary>Progress of a long operation; <paramref name="Fraction"/> runs from 0 to 1.</summary>
public readonly record struct OperationProgress(OperationPhase Phase, double Fraction);
