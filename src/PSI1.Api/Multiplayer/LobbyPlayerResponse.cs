namespace PSI1.Api.Multiplayer;

// A player as the clients see them. The connection id stays on the server.
public record LobbyPlayerResponse(
    int UserId,
    string Username,
    bool IsHost
);
