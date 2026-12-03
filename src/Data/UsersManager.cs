namespace InXeLaTeXbot.Data;

/// <summary>
/// Manages the set of known users. Presence in the unified store is the only state kept
/// for a user who has not customized anything.
/// </summary>
public sealed class UsersManager : IUsersManager {
    private readonly IUserDataStore _userDataStore;

    public UsersManager(IUserDataStore? userDataStore = null) {
        _userDataStore = userDataStore ?? new UserDataStore();
    }

    public IReadOnlyCollection<Int64> GetKnownUsers() {
        return _userDataStore.GetKnownUserIds();
    }

    public Boolean IsKnownUser(Int64 userId) {
        return _userDataStore.Contains(userId);
    }

    public void AddUser(Int64 userId) {
        _userDataStore.GetOrCreate(userId);
    }
}
