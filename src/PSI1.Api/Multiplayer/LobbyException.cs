namespace PSI1.Api.Multiplayer;

// Base class for broken lobby rules. Its message is shown to the player.
public abstract class LobbyException : Exception
{
    protected LobbyException(string message) : base(message) { }
}