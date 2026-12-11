namespace PSI1.Api.Multiplayer;

// A player in a lobby. ConnectionId is the player's SignalR connection,
// so it stays on the server and clients get LobbyPlayerResponse instead.
public record LobbyPlayer(
    int UserId,
    string Username,
    string ConnectionId
);
