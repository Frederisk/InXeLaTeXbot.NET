namespace InXeLaTeXbot.Data;

/// <summary>
/// Persistence boundary for the unified user database. Implementations must serialize
/// concurrent access because the bot handles updates from several background tasks.
/// </summary>
public interface IUserDataStore {
    IReadOnlyCollection<Int64> GetKnownUserIds();

    Boolean Contains(Int64 userId);

    UserRecord? Find(Int64 userId);

    UserRecord GetOrCreate(Int64 userId);

    /// <summary>
    /// Applies a read-modify-write operation under a single lock and persists the result.
    /// </summary>
    void Update(Int64 userId, Action<UserRecord> update);

    void SetMany(IEnumerable<KeyValuePair<Int64, UserRecord>> records);
}
