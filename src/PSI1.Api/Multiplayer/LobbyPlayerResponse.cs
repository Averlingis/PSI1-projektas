namespace PSI1.Api.Multiplayer;

// a player as the clients see them and the connection id stays on the server
public record LobbyPlayerResponse(
    int UserId,
    string Username,
    bool IsHost
);