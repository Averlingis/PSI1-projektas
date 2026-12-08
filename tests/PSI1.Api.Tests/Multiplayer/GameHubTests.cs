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
}