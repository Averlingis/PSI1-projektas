using Microsoft.AspNetCore.SignalR;

namespace PSI1.Api.Multiplayer;

// inherits HubException, so SignalR sends this message to the player
public class GameAlreadyStartedException : HubException
{
    public GameAlreadyStartedException() : base("The game has already started.")
    {
    }
}