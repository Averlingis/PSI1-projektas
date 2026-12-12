namespace PSI1.Api.Multiplayer;

// One multiplayer lobby, kept in server memory.
public class Lobby
{
    public const int MaxPlayers = 10;

    // Several players can join and leave at the same time, and List isn't safe,
    // so the players are read and changed only under this lock.
    // Status is changed under it too, so a player can't join while the game is starting.
    private readonly Lock _lock = new();
    private readonly List<LobbyPlayer> _players = [];

    public string Code { get; }
    public LobbyQuiz Quiz { get; }
    public int HostUserId { get; private set; }
    public LobbyStatus Status { get; private set; } = LobbyStatus.Waiting;
    public DateTimeOffset CreatedAt { get; }

    public Lobby(string code, LobbyQuiz quiz, LobbyPlayer host, DateTimeOffset createdAt)
    {
        Code = code;
        Quiz = quiz;
        HostUserId = host.UserId;
        _players.Add(host);
        CreatedAt = createdAt;
    }

    // Adds a player while the game hasn't started and there is room.
    // A player who is already in the lobby isn't added twice.
    public void AddPlayer(LobbyPlayer player)
    {
        lock (_lock)
        {
            if (Status != LobbyStatus.Waiting)
            {
                throw new GameAlreadyStartedException();
            }

            if (_players.Any(p => p.UserId == player.UserId))
            {
                return;
            }

            if (_players.Count >= MaxPlayers)
            {
                throw new LobbyFullException();
            }

            _players.Add(player);
        }
    }

    // Removes the player with this user id, if they are in the lobby.
    public void RemovePlayer(int userId)
    {
        lock (_lock)
        {
            _players.RemoveAll(p => p.UserId == userId);
        }
    }

    public bool HasPlayer(int userId)
    {
        lock (_lock)
        {
            return _players.Any(p => p.UserId == userId);
        }
    }

    // A copy of the players, so the list can be read while others join or leave.
    public List<LobbyPlayer> GetPlayers()
    {
        lock (_lock)
        {
            return [.. _players];
        }
    }

    // Starts the game. After that nobody can join.
    public void Start()
    {
        lock (_lock)
        {
            Status = LobbyStatus.Playing;
        }
    }
}
