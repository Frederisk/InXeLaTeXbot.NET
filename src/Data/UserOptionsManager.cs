using InXeLaTeXbot.Configuration;
using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Data;

/// <summary>
/// Exposes per-user options on top of the unified user database. Values that the user has
/// not set fall back to the bot-wide settings.
/// </summary>
public sealed class UserOptionsManager : IUserOptionsManager {
    private readonly IUserDataStore _userDataStore;
    private readonly ISettingsProvider _settingsProvider;

    public UserOptionsManager(IUserDataStore? userDataStore = null, ISettingsProvider? settingsProvider = null) {
        _userDataStore = userDataStore ?? new UserDataStore();
        _settingsProvider = settingsProvider ?? new SettingsProvider();
    }

    public Int64 GetDpiOption(Int64 userId) {
        return this.GetUserOptions(userId).Dpi ?? _settingsProvider.Current.DefaultDpi;
    }

    public void SetDpiOption(Int64 userId, Int64 value) {
        _userDataStore.Update(userId, record => record.Dpi = value);
    }

    public Boolean GetCodeInCaptionOption(Int64 userId) {
        return this.GetUserOptions(userId).ShowCodeInCaption ?? _settingsProvider.Current.ShowCodeInCaptionByDefault;
    }

    public void SetCodeInCaptionOption(Int64 userId, Boolean value) {
        _userDataStore.Update(userId, record => record.ShowCodeInCaption = value);
    }

    public TeXEngine GetEngineOption(Int64 userId) {
        return this.GetUserOptions(userId).Engine ?? _settingsProvider.Current.DefaultEngine;
    }

    public void SetEngineOption(Int64 userId, TeXEngine? engine) {
        _userDataStore.Update(userId, record => record.Engine = engine);
    }

    public UserOptions GetUserOptions(Int64 userId) {
        UserRecord? record = _userDataStore.Find(userId);
        return new UserOptions {
            Dpi = record?.Dpi,
            ShowCodeInCaption = record?.ShowCodeInCaption,
            Engine = record?.Engine,
        };
    }

    public void SetUserOptions(Int64 userId, UserOptions userOptions) {
        _userDataStore.Update(userId, record => {
            record.Dpi = userOptions.Dpi;
            record.ShowCodeInCaption = userOptions.ShowCodeInCaption;
            record.Engine = userOptions.Engine;
        });
    }

    public UserOptions GetDefaultUserOptions() {
        BotSettings settings = _settingsProvider.Current;
        return new UserOptions {
            ShowCodeInCaption = settings.ShowCodeInCaptionByDefault,
            Dpi = settings.DefaultDpi,
            Engine = settings.DefaultEngine,
        };
    }
}
