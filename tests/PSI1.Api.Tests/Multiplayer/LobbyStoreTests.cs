using System.Collections.Concurrent;

using Microsoft.Extensions.Time.Testing;

using PSI1.Api.Models;
using PSI1.Api.Multiplayer;

namespace PSI1.Api.Tests.Multiplayer;

public class LobbyStoreTests
{
    private static readonly LobbyQuiz Quiz = new(1, "Food basics", 10, Language.Lithuanian, Category.Food);
    private readonly FakeTimeProvider _time = new();
    private readonly LobbyStore _store;

    // xUnit creates a new instance for every test, so each test gets an empty store.
    public LobbyStoreTests()
    {
        _store = new LobbyStore(_time);
    }

    private static LobbyPlayer Player(int userId) => new(userId, $"user{userId}", $"connection{userId}");

    // fills the store up to the limit, every lobby with a different host
    private List<Lobby> CreateMaxLobbies()
    {
        var lobbies = new List<Lobby>();

        for (var userId = 1; userId <= LobbyStore.MaxLobbies; userId++)
        {
            lobbies.Add(_store.Create(Player(userId), Quiz));
        }

        return lobbies;
    }

    [Fact]
    public void Create_AddsHostAsFirstPlayer()
    {
        var host = Player(1);

        var lobby = _store.Create(host, Quiz);

        Assert.Equal(host, Assert.Single(lobby.GetPlayers()));
        Assert.Equal(host.UserId, lobby.HostUserId);
    }

    [Fact]
    public void Create_SetsCreatedAtFromTimeProvider()
    {
        var lobby = _store.Create(Player(1), Quiz);

        Assert.Equal(_time.GetUtcNow(), lobby.CreatedAt);
    }

    [Fact]
    public void Create_ManyLobbies_CodesAreUnique()
    {
        var lobbies = CreateMaxLobbies();

        Assert.Equal(LobbyStore.MaxLobbies, lobbies.Select(lobby => lobby.Code).Distinct().Count());
    }

    [Fact]
    public void Create_HostAlreadyHasLobby_RemovesOldLobby()
    {
        var host = Player(1);
        var first = _store.Create(host, Quiz);

        var second = _store.Create(host, Quiz);

        Assert.Null(_store.Get(first.Code));
        Assert.Same(second, _store.Get(second.Code));
    }

    [Fact]
    public void Create_LimitReached_Throws()
    {
        CreateMaxLobbies();

        Assert.Throws<LobbyLimitReachedException>(() => _store.Create(Player(LobbyStore.MaxLobbies + 1), Quiz));
    }

    [Fact]
    public void Create_LimitReachedAndHostHasLobby_ReplacesIt()
    {
        CreateMaxLobbies();

        var lobby = _store.Create(Player(1), Quiz);

        Assert.Same(lobby, _store.Get(lobby.Code));
    }

    [Fact]
    public void Create_ManyAtTheSameTime_KeepsTheLimit()
    {
        var created = 0;

        Parallel.For(1, LobbyStore.MaxLobbies * 2 + 1, userId =>
        {
            try
            {
                _store.Create(Player(userId), Quiz);
                Interlocked.Increment(ref created);
            }
            catch (LobbyLimitReachedException)
            {
                // expected for the hosts over the limit
            }
        });

        Assert.Equal(LobbyStore.MaxLobbies, created);
    }

    [Fact]
    public void Create_SameHostAtTheSameTime_KeepsOneLobby()
    {
        var lobbies = new ConcurrentBag<Lobby>();

        Parallel.For(0, 100, _ => lobbies.Add(_store.Create(Player(1), Quiz)));

        Assert.Single(lobbies, lobby => _store.Get(lobby.Code) is not null);
    }

    [Fact]
    public void Get_ExistingCode_ReturnsLobby()
    {
        var lobby = _store.Create(Player(1), Quiz);

        Assert.Same(lobby, _store.Get(lobby.Code));
    }

    [Fact]
    public void Get_UnknownCode_ReturnsNull()
    {
        Assert.Null(_store.Get("ABCDEF"));
    }

    [Fact]
    public void Get_LowerCaseCode_ReturnsLobby()
    {
        var lobby = _store.Create(Player(1), Quiz);

        Assert.Same(lobby, _store.Get(lobby.Code.ToLowerInvariant()));
    }

    [Fact]
    public void Remove_ExistingCode_RemovesLobby()
    {
        var lobby = _store.Create(Player(1), Quiz);

        _store.Remove(lobby.Code);

        Assert.Null(_store.Get(lobby.Code));
    }

    [Fact]
    public void Remove_LowerCaseCode_RemovesLobby()
    {
        var lobby = _store.Create(Player(1), Quiz);

        _store.Remove(lobby.Code.ToLowerInvariant());

        Assert.Null(_store.Get(lobby.Code));
    }
    [Fact]
    public void Join_ValidCode_AddsPlayer()
    {
        var lobby = _store.Create(Player(1), Quiz);

        var joined = _store.Join(lobby.Code, Player(2));

        Assert.Same(lobby, joined);
        Assert.Equal(new[] { Player(1), Player(2) }, lobby.GetPlayers());
    }

    [Fact]
    public void Join_LowerCaseCode_AddsPlayer()
    {
        var lobby = _store.Create(Player(1), Quiz);

        _store.Join(lobby.Code.ToLowerInvariant(), Player(2));

        Assert.Equal(2, lobby.GetPlayers().Count);
    }

    [Fact]
    public void Join_UnknownCode_Throws()
    {
        Assert.Throws<LobbyNotFoundException>(() => _store.Join("ABCDEF", Player(1)));
    }

    [Fact]
    public void Join_StartedGame_Throws()
    {
        var lobby = _store.Create(Player(1), Quiz);
        lobby.Start();

        Assert.Throws<GameAlreadyStartedException>(() => _store.Join(lobby.Code, Player(2)));
        Assert.Single(lobby.GetPlayers());
    }

    [Fact]
    public void Join_FullLobby_Throws()
    {
        var lobby = _store.Create(Player(1), Quiz);
        for (var userId = 2; userId <= Lobby.MaxPlayers; userId++)
        {
            _store.Join(lobby.Code, Player(userId));
        }

        Assert.Throws<LobbyFullException>(() => _store.Join(lobby.Code, Player(Lobby.MaxPlayers + 1)));
        Assert.Equal(Lobby.MaxPlayers, lobby.GetPlayers().Count);
    }

    [Fact]
    public void Join_SamePlayerTwice_AddsOnce()
    {
        var lobby = _store.Create(Player(1), Quiz);

        _store.Join(lobby.Code, Player(2));
        _store.Join(lobby.Code, Player(2));

        Assert.Equal(2, lobby.GetPlayers().Count);
    }

    [Fact]
    public void Join_ManyAtTheSameTime_KeepsMaxPlayers()
    {
        var lobby = _store.Create(Player(1), Quiz);

        Parallel.For(2, Lobby.MaxPlayers * 3, userId =>
        {
            try
            {
                _store.Join(lobby.Code, Player(userId));
            }
            catch (LobbyFullException)
            {
                // expected for the players over the limit
            }
        });

        Assert.Equal(Lobby.MaxPlayers, lobby.GetPlayers().Count);
        Assert.Equal(lobby.GetPlayers().Count, lobby.GetPlayers().Select(p => p.UserId).Distinct().Count());
    }
}
