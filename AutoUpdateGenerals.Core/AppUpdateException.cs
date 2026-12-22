namespace AutoUpdateGenerals.Core;

/// <summary>An update could not be applied. The message is the full text for the update strip.</summary>
public sealed class AppUpdateException(string message, Exception? inner = null) : Exception(message, inner);
