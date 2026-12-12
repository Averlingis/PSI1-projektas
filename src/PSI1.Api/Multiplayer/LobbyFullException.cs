using Microsoft.AspNetCore.SignalR;

namespace PSI1.Api.Multiplayer;

// Thrown when a player joins a lobby that already has Lobby.MaxPlayers players.
// It inherits HubException, so SignalR sends this message to the player.
public class LobbyFullException : HubException
{
    public LobbyFullException() : base("The lobby is full.")
    {
    }
}
