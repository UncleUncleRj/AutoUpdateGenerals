namespace AutoUpdateGenerals.Core;

public sealed class GitHubException(string message, Exception? inner = null) : Exception(message, inner);
