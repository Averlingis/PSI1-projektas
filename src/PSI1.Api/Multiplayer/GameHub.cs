using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace PSI1.Api.Multiplayer;

[Authorize]
public class GameHub : Hub
{
    // temporary: checks that the connection works, replaced by lobby methods in the next tasks
    public Task Ping(string message) => Clients.All.SendAsync("Pong", message);
}