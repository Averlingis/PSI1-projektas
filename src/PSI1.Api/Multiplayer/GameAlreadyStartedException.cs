using Microsoft.AspNetCore.SignalR;

namespace PSI1.Api.Multiplayer;

// Thrown when a player joins a lobby whose game has already started.
// It inherits HubException, so SignalR sends this message to the player.
public class GameAlreadyStartedException : HubException
{
    public GameAlreadyStartedException() : base("The game has already started.")
    {
    }
}
