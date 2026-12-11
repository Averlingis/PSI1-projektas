using Microsoft.AspNetCore.SignalR;

namespace PSI1.Api.Multiplayer;

// Thrown when no lobby has the code the player entered.
// It inherits HubException, so SignalR sends this message to the player.
public class LobbyNotFoundException : HubException
{
    public LobbyNotFoundException() : base("Lobby not found.")
    {
    }
}
