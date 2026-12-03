namespace InXeLaTeXbot.Configuration;

public interface ISettingsProvider {
    /// <summary>
    /// Returns a snapshot of the current settings. Callers may modify the returned
    /// instance without affecting the provider.
    /// </summary>
    BotSettings Current { get; }
}
