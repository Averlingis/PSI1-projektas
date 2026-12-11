using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace PSI1.Api.Multiplayer;

// Keeps all lobbies in server memory. It is a singleton, because hub instances
// are created for every call and can't keep state.
public class LobbyStore
{
    public const int MaxLobbies = 50;
    private const int CodeLength = 6;

    // Without I, O, 0 and 1, which are easy to mix up.
    private const string CodeCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    // Codes are compared ignoring case.
    private readonly ConcurrentDictionary<string, Lobby> _lobbies = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeProvider _timeProvider;

    // Create checks the host's old lobby and the limit and adds the new lobby as one step, so only one Create runs at a time.
    private readonly Lock _createLock = new();

    public int Count => _lobbies.Count;

    public LobbyStore(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public Lobby Create(LobbyPlayer host, LobbyQuiz quiz)
    {
        lock (_createLock)
        {
            // A user has at most one lobby, so the host's old lobby is removed first.
            var oldLobby = _lobbies.Values.FirstOrDefault(lobby => lobby.HostUserId == host.UserId);

            if (oldLobby is not null)
            {
                Remove(oldLobby.Code);
            }

            if (_lobbies.Count >= MaxLobbies)
            {
                throw new LobbyLimitReachedException();
            }

            // A new code is tried until a free one is found. RandomNumberGenerator makes the codes hard to guess.
            while (true)
            {
                var code = RandomNumberGenerator.GetString(CodeCharacters, CodeLength);
                var lobby = new Lobby(code, quiz, host, _timeProvider.GetUtcNow());

                if (_lobbies.TryAdd(code, lobby))
                {
                    return lobby;
                }
            }
        }
    }

    public Lobby? Get(string code)
    {
        return _lobbies.TryGetValue(code, out var lobby) ? lobby : null;
    }

    // Adds a player to an existing lobby and returns the lobby.
    public Lobby Join(string code, LobbyPlayer player)
    {
        var lobby = Get(code) ?? throw new LobbyNotFoundException();

        lobby.AddPlayer(player);

        return lobby;
    }

    // The lobby the user is in, or null.
    public Lobby? FindByPlayer(int userId)
    {
        return _lobbies.Values.FirstOrDefault(lobby => lobby.HasPlayer(userId));
    }

    public void Remove(string code)
    {
        _lobbies.TryRemove(code, out _);
    }
}
