namespace InXeLaTeXbot.Data;

public interface IUsersManager {
    IReadOnlyCollection<Int64> GetKnownUsers();

    Boolean IsKnownUser(Int64 userId);

    void AddUser(Int64 userId);
}
