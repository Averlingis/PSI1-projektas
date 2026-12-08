namespace PSI1.Api.Multiplayer;

public class LobbyLimitReachedException : LobbyException
{
    public LobbyLimitReachedException(string message = "Too many lobbies right now. Try again later.")
        : base(message)
    {
    }
}