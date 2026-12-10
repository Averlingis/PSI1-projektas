using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace PSI1.Api.Multiplayer;

// Keeps all lobbies in server memory. It is a singleton, because hub instances
// are created for every call and can't keep state.
public class LobbyStore
{
    public const int MaxLobbies = 50;
    private const int CodeLength = 6;
    private const string CodeCharacters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    // codes are compared ignoring case
    private readonly ConcurrentDictionary<string, Lobby> _lobbies = new(StringComparer.OrdinalIgnoreCase);
    private readonly TimeProvider _timeProvider;
    private readonly Lock _createLock = new();

    public LobbyStore(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public int Count => _lobbies.Count;

    public Lobby Create(LobbyPlayer host, LobbyQuiz quiz)
    {
        lock (_createLock)
        {
            // a user has at most one lobby, so the host's old lobby is removed first.
            var oldLobby = _lobbies.Values.FirstOrDefault(lobby => lobby.HostUserId == host.UserId);

            if (oldLobby is not null)
            {
                Remove(oldLobby.Code);
            }

            if (_lobbies.Count >= MaxLobbies)
            {
                throw new LobbyLimitReachedException();
            }

            // a new code is tried until a free one is found.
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

    // adds a player to an existing lobby and returns the lobby
    public Lobby Join(string code, LobbyPlayer player)
    {
        var lobby = Get(code) ?? throw new LobbyNotFoundException();

        lobby.AddPlayer(player);

        return lobby;
    }

    // the lobby the user is in, or null
    public Lobby? FindByPlayer(int userId)
    {
        return _lobbies.Values.FirstOrDefault(lobby => lobby.HasPlayer(userId));
    }

    public void Remove(string code)
    {
        _lobbies.TryRemove(code, out _);
    }
}