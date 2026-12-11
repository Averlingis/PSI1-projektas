using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

using PSI1.Api.Data;
using PSI1.Api.Extensions;
using PSI1.Api.Models;

namespace PSI1.Api.Multiplayer;

// The multiplayer hub at /hubs/game. A new instance is created for every call, so the lobbies are kept in LobbyStore.
[Authorize]
public class GameHub : Hub
{
    private readonly AppDbContext _db;
    private readonly LobbyStore _lobbyStore;

    public GameHub(AppDbContext db, LobbyStore lobbyStore)
    {
        _db = db;
        _lobbyStore = lobbyStore;
    }

    // Creates a lobby for a quiz the caller can use and returns its join code.
    public async Task<string> CreateLobby(int quizId)
    {
        var player = await CreatePlayerAsync();

        var quiz = await _db.Quizzes
            .AsNoTracking()
            .AccessibleBy(player.UserId)
            .Where(q => q.Id == quizId)
            // Questions isn't mapped, so the count goes through the private questions field.
            .Select(q => new LobbyQuiz(
                q.Id, 
                q.Title, 
                EF.Property<ICollection<Question>>(q, "questions").Count, 
                q.Language, 
                q.Category))
            .FirstOrDefaultAsync();

        if (quiz is null)
        {
            throw new QuizNotFoundException();
        }

        // A user is in one lobby at a time. The old one is left only after the new one exists.
        var oldLobby = _lobbyStore.FindByPlayer(player.UserId);

        var lobby = _lobbyStore.Create(player, quiz);

        if (oldLobby is not null)
        {
            await LeaveAsync(oldLobby, player.UserId);
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, lobby.Code);
        await SendPlayersUpdatedAsync(lobby);

        return lobby.Code;
    }

    // Joins an existing lobby by its code and returns the lobby's quiz.
    public async Task<LobbyQuiz> JoinLobby(string code)
    {
        var player = await CreatePlayerAsync();

        // A user is in one lobby at a time. The old one is left only after the join worked,
        // so a wrong code or a full lobby doesn't throw the player out of their current lobby.
        var oldLobby = _lobbyStore.FindByPlayer(player.UserId);

        var lobby = _lobbyStore.Join(code, player);

        if (oldLobby is not null && oldLobby != lobby)
        {
            await LeaveAsync(oldLobby, player.UserId);
        }

        // The group is named after the lobby's own code, so a lowercase code joins the same group.
        await Groups.AddToGroupAsync(Context.ConnectionId, lobby.Code);
        await SendPlayersUpdatedAsync(lobby);

        return lobby.Quiz;
    }

    // Removes the caller from their lobby and tells the others.
    public async Task LeaveLobby()
    {
        var userId = Context.User!.GetUserId();

        var lobby = _lobbyStore.FindByPlayer(userId);
        if (lobby is not null)
        {
            await LeaveAsync(lobby, userId);
        }
    }

    // Removes the player from the lobby and its group, then sends the others the new list.
    // The connection is removed from the group first, so only the others get the update.
    private async Task LeaveAsync(Lobby lobby, int userId)
    {
        lobby.RemovePlayer(userId);

        await Groups.RemoveFromGroupAsync(Context.ConnectionId, lobby.Code);
        await SendPlayersUpdatedAsync(lobby);
    }

    // Sends everyone in the lobby's group the current player list.
    private Task SendPlayersUpdatedAsync(Lobby lobby)
    {
        var players = lobby.GetPlayers()
            .Select(p => new LobbyPlayerResponse(p.UserId, p.Username, p.UserId == lobby.HostUserId))
            .ToList();

        return Clients.Group(lobby.Code).SendAsync("PlayersUpdated", players);
    }

    // The caller as a player. The username is read from the DB, because it can be changed.
    private async Task<LobbyPlayer> CreatePlayerAsync()
    {
        var user = await _db.GetCurrentUserAsync(Context.User!);

        return new LobbyPlayer(user.Id, user.Username, Context.ConnectionId);
    }
}