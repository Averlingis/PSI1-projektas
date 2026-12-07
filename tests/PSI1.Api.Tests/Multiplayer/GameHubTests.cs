using System.Net;

using Microsoft.AspNetCore.SignalR.Client;

namespace PSI1.Api.Tests.Multiplayer;

public class GameHubTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public GameHubTests(ApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Ping_FromOneClient_IsReceivedByAnother()
    {
        var senderToken = await _factory.CreateTokenAsync();
        var listenerToken = await _factory.CreateTokenAsync();

        await using var sender = _factory.CreateHubConnection(senderToken);
        await using var listener = _factory.CreateHubConnection(listenerToken);

        // completes when the listener receives "Pong"
        var received = new TaskCompletionSource<string>();
        listener.On<string>("Pong", message => received.TrySetResult(message));

        await sender.StartAsync();
        await listener.StartAsync();

        await sender.InvokeAsync("Ping", "hello");

        var message = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("hello", message);
    }

    [Fact]
    public async Task Connect_WithoutToken_IsRejected()
    {
        await using var connection = _factory.CreateHubConnection(null);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => connection.StartAsync());

        Assert.Equal(HttpStatusCode.Unauthorized, exception.StatusCode);
    }
}