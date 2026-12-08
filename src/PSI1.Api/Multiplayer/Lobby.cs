namespace PSI1.Api.Multiplayer;

// One multiplayer lobby, kept in server memory.
public class Lobby
{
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
}