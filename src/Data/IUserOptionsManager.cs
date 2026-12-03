using InXeLaTeXbot.TeX;

namespace InXeLaTeXbot.Data;

public interface IUserOptionsManager {
    Int64 GetDpiOption(Int64 userId);

    void SetDpiOption(Int64 userId, Int64 value);

    Boolean GetCodeInCaptionOption(Int64 userId);

    void SetCodeInCaptionOption(Int64 userId, Boolean value);

    TeXEngine GetEngineOption(Int64 userId);

    void SetEngineOption(Int64 userId, TeXEngine? engine);

    UserOptions GetUserOptions(Int64 userId);

    void SetUserOptions(Int64 userId, UserOptions userOptions);

    UserOptions GetDefaultUserOptions();
}
