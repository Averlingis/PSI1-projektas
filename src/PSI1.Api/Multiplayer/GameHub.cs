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
        var user = await _db.GetCurrentUserAsync(Context.User!);

        var quiz = await _db.Quizzes
            .AsNoTracking()
            .AccessibleBy(user.Id)
            .Where(q => q.Id == quizId)
            .Select(q => new LobbyQuiz(q.Id, q.Title, EF.Property<ICollection<Question>>(q, "questions").Count, q.Language, q.Category))
            .FirstOrDefaultAsync();

        if (quiz is null)
        {
            throw new QuizNotFoundException();
        }

        var host = new LobbyPlayer(user.Id, user.Username, Context.ConnectionId);

        var lobby = _lobbyStore.Create(host, quiz);

        await Groups.AddToGroupAsync(Context.ConnectionId, lobby.Code);

        return lobby.Code;
    }
}