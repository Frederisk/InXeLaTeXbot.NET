using System.Text.Json;

namespace InXeLaTeXbot;

/// <summary>
/// Stores the known users. The Python implementation pickled a dictionary of user ids to
/// arbitrary dictionaries; the C# port keeps that shape and stores it as JSON.
/// </summary>
public sealed class UsersManager : IUsersManager {
    private readonly String _usersFile;
    private readonly Lock _lock = new();

    public UsersManager(String usersFile = "./resources/users.json") {
        _usersFile = usersFile;
    }

    public ICollection<Int64> GetKnownUsers() {
        lock (_lock) {
            return ReadUsers().Keys;
        }
    }

    public Dictionary<String, Object?> GetUser(Int64 userId) {
        lock (_lock) {
            return ReadUsers()[userId];
        }
    }

    public void SetUser(Int64 userId, Dictionary<String, Object?> user) {
        lock (_lock) {
            Dictionary<Int64, Dictionary<String, Object?>> options = ReadUsers();
            options[userId] = user;
            WriteUsers(options);
        }
    }

    private Dictionary<Int64, Dictionary<String, Object?>> ReadUsers() {
        String json = File.ReadAllText(_usersFile);
        return JsonSerializer.Deserialize<Dictionary<Int64, Dictionary<String, Object?>>>(json)
               ?? new Dictionary<Int64, Dictionary<String, Object?>>();
    }

    private void WriteUsers(Dictionary<Int64, Dictionary<String, Object?>> users) {
        File.WriteAllText(_usersFile, JsonSerializer.Serialize(users));
    }
}
