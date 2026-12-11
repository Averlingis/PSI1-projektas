using Microsoft.AspNetCore.SignalR;

namespace PSI1.Api.Multiplayer;

// Thrown when a lobby is created while LobbyStore.MaxLobbies lobbies already exist.
// It inherits HubException, so SignalR sends this message to the player.
public class LobbyLimitReachedException : HubException
{
    public LobbyLimitReachedException() : base("Too many lobbies right now. Try again later.")
    {
    }
}
