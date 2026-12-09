using Microsoft.AspNetCore.SignalR;

namespace PSI1.Api.Multiplayer;

// inherits HubException, so SignalR sends this message to the player
public class LobbyLimitReachedException : HubException
{
    public LobbyLimitReachedException() : base("Too many lobbies right now. Try again later.")
    {
    }
}