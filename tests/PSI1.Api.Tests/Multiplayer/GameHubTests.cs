using System.Net;

using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

using PSI1.Api.Multiplayer;

namespace PSI1.Api.Tests.Multiplayer;

public class GameHubTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public GameHubTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreateLobby_AccessibleQuiz_ReturnsCode()
    {
        var token = await _factory.CreateTokenAsync();
        var quizId = await _factory.CreateQuizAsync();

        await using var connection = _factory.CreateHubConnection(token);
        await connection.StartAsync();

        var code = await connection.InvokeAsync<string>("CreateLobby", quizId);

        var lobby = _factory.Services.GetRequiredService<LobbyStore>().Get(code);

        Assert.NotNull(lobby);
        Assert.Equal(quizId, lobby.Quiz.QuizId);
        Assert.Equal(3, lobby.Quiz.QuestionCount);
    }

    [Fact]
    public async Task CreateLobby_OtherUsersPrivateQuiz_IsRejected()
    {
        using var ownerClient = await _factory.CreateAuthenticatedClientAsync();
        var quizId = await _factory.CreateQuizAsync(ApiFactory.GetUserId(ownerClient), false);

        var token = await _factory.CreateTokenAsync();

        await using var connection = _factory.CreateHubConnection(token);
        await connection.StartAsync();

        var exception = await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync<string>("CreateLobby", quizId));

        Assert.Contains("Quiz not found.", exception.Message);
    }

    [Fact]
    public async Task Connect_WithoutToken_IsRejected()
    {
        await using var connection = _factory.CreateHubConnection(null);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
    }
    private LobbyStore Store => _factory.Services.GetRequiredService<LobbyStore>();

    // a connection for a new user; it must stay open while the test runs
    private async Task<HubConnection> ConnectAsync()
    {
        var connection = _factory.CreateHubConnection(await _factory.CreateTokenAsync());
        await connection.StartAsync();

        return connection;
    }

    private async Task<string> CreateLobbyAsync(HubConnection host)
    {
        return await host.InvokeAsync<string>("CreateLobby", await _factory.CreateQuizAsync());
    }

    [Fact]
    public async Task JoinLobby_ValidCode_ReturnsQuizAndAddsPlayer()
    {
        await using var host = await ConnectAsync();
        var code = await CreateLobbyAsync(host);
        await using var player = await ConnectAsync();

        var quiz = await player.InvokeAsync<LobbyQuiz>("JoinLobby", code);

        Assert.Equal("Family Vocabulary", quiz.Title);
        Assert.Equal(3, quiz.QuestionCount);
        Assert.Equal(2, Store.Get(code)!.Players.Count);
    }

    [Fact]
    public async Task JoinLobby_UnknownCode_IsRejected()
    {
        await using var player = await ConnectAsync();

        // codes never contain "0", so this code can't exist
        var exception = await Assert.ThrowsAsync<HubException>(
            () => player.InvokeAsync<LobbyQuiz>("JoinLobby", "000000"));

        Assert.Contains("Lobby not found.", exception.Message);
    }

    [Fact]
    public async Task JoinLobby_StartedGame_IsRejected()
    {
        await using var host = await ConnectAsync();
        var code = await CreateLobbyAsync(host);
        Store.Get(code)!.Start();
        await using var player = await ConnectAsync();

        var exception = await Assert.ThrowsAsync<HubException>(
            () => player.InvokeAsync<LobbyQuiz>("JoinLobby", code));

        Assert.Contains("The game has already started.", exception.Message);
    }

    [Fact]
    public async Task JoinLobby_FullLobby_IsRejected()
    {
        await using var host = await ConnectAsync();
        var code = await CreateLobbyAsync(host);
        // fills the rest of the lobby directly, negative ids never belong to a real user
        for (var i = 1; i < Lobby.MaxPlayers; i++)
        {
            Store.Join(code, new LobbyPlayer(-i, $"player{i}", $"connection{i}"));
        }
        await using var player = await ConnectAsync();

        var exception = await Assert.ThrowsAsync<HubException>(
            () => player.InvokeAsync<LobbyQuiz>("JoinLobby", code));

        Assert.Contains("The lobby is full.", exception.Message);
    }

    [Fact]
    public async Task JoinLobby_Twice_AddsPlayerOnce()
    {
        await using var host = await ConnectAsync();
        var code = await CreateLobbyAsync(host);
        await using var player = await ConnectAsync();

        await player.InvokeAsync<LobbyQuiz>("JoinLobby", code);
        await player.InvokeAsync<LobbyQuiz>("JoinLobby", code);

        Assert.Equal(2, Store.Get(code)!.Players.Count);
    }
}