namespace InXeLaTeXbot;

public interface IUsersManager {
    ICollection<Int64> GetKnownUsers();

    Dictionary<String, Object?> GetUser(Int64 userId);

    void SetUser(Int64 userId, Dictionary<String, Object?> user);
}
