using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

using PSI1.Api.Data;
using PSI1.Api.Extensions;
using PSI1.Api.Models;

namespace PSI1.Api.Multiplayer;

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

    // creates a lobby for a quiz the caller can use and returns its join code
    public async Task<string> CreateLobby(int quizId)
    {
        var player = await CreatePlayerAsync();

        var quiz = await _db.Quizzes
            .AsNoTracking()
            .AccessibleBy(player.UserId)
            .Where(q => q.Id == quizId)
            .Select(q => new LobbyQuiz(q.Id, q.Title, EF.Property<ICollection<Question>>(q, "questions").Count, q.Language, q.Category))
            .FirstOrDefaultAsync();

        if (quiz is null)
        {
            throw new QuizNotFoundException();
        }

        var lobby = _lobbyStore.Create(player, quiz);

        await Groups.AddToGroupAsync(Context.ConnectionId, lobby.Code);

        return lobby.Code;
    }

    // joins an existing lobby by its code and returns the lobby's quiz
    public async Task<LobbyQuiz> JoinLobby(string code)
    {
        var player = await CreatePlayerAsync();

        var lobby = _lobbyStore.Join(code, player);

        // the group is named after the lobby's own code, so a lower-case code joins the same group
        await Groups.AddToGroupAsync(Context.ConnectionId, lobby.Code);

        return lobby.Quiz;
    }

    // the caller as a player: the username is read from the DB, because it can be changed
    private async Task<LobbyPlayer> CreatePlayerAsync()
    {
        var user = await _db.GetCurrentUserAsync(Context.User!);

        return new LobbyPlayer(user.Id, user.Username, Context.ConnectionId);
    }
}