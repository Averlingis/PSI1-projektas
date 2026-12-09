namespace PSI1.Api.Multiplayer;

// One multiplayer lobby, kept in server memory.
public class Lobby
{
    public const int MaxPlayers = 10;

    // several players can join at the same time and List isn't safe,
    // so Players and Status are changed only under this lock
    private readonly Lock _lock = new();

    public string Code { get; }
    public LobbyQuiz Quiz { get; }
    public int HostUserId { get; private set; }
    public List<LobbyPlayer> Players { get; } = [];
    public LobbyStatus Status { get; private set; } = LobbyStatus.Waiting;
    public DateTimeOffset CreatedAt { get; }

    public Lobby(string code, LobbyQuiz quiz, LobbyPlayer host, DateTimeOffset createdAt)
    {
        Code = code;
        Quiz = quiz;
        HostUserId = host.UserId;
        Players.Add(host);
        CreatedAt = createdAt;
    }

    // adds a player while the game hasn't started and there is room
    public void AddPlayer(LobbyPlayer player)
    {
        lock (_lock)
        {
            if (Status != LobbyStatus.Waiting)
            {
                throw new GameAlreadyStartedException();
            }

            if (Players.Any(p => p.UserId == player.UserId))
            {
                return;
            }

            if (Players.Count >= MaxPlayers)
            {
                throw new LobbyFullException();
            }

            Players.Add(player);
        }
    }

    // removes the player with this user id, if they are in the lobby
    public void RemovePlayer(int userId)
    {
        lock (_lock)
        {
            Players.RemoveAll(p => p.UserId == userId);
        }
    }

    public bool HasPlayer(int userId)
    {
        lock (_lock)
        {
            return Players.Any(p => p.UserId == userId);
        }
    }

    // a copy of the players, so the list can be read while others join or leave
    public List<LobbyPlayer> GetPlayers()
    {
        lock (_lock)
        {
            return [.. Players];
        }
    }

    // starts the game, after that nobody can join
    public void Start()
    {
        lock (_lock)
        {
            Status = LobbyStatus.Playing;
        }
    }
}