namespace PSI1.Api.Multiplayer;

// Player in a lobby.
public record LobbyPlayer(
    int UserId,
    string Username,
    string ConnectionId
);