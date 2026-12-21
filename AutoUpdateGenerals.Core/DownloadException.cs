namespace AutoUpdateGenerals.Core;

public sealed class DownloadException(string message, Exception? inner = null) : Exception(message, inner);
