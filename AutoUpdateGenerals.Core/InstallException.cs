namespace AutoUpdateGenerals.Core;

public sealed class InstallException(string message, Exception? inner = null) : Exception(message, inner);
