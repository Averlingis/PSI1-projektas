using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using PSI1.Api.Data;
using PSI1.Api.DTOs;
using PSI1.Api.Models;
using PSI1.Api.Services;

namespace PSI1.Api.Tests.Controllers;

public class ProfileAchievementsTests : IClassFixture<ApiFactory>
{
    // achievements come back as strings ("FirstSteps"), so the enum converter is needed
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly ApiFactory _factory;

    public ProfileAchievementsTests(ApiFactory factory)
    {
        _factory = factory;
    }

    private static int GetUserId(HttpClient client)
    {
        var token = client.DefaultRequestHeaders.Authorization!.Parameter;
        return int.Parse(new JwtSecurityTokenHandler().ReadJwtToken(token).Subject);
    }

    // saves an unlocked achievement directly, so the test doesn't depend on the unlock rules
    private async Task UnlockAsync(int userId, Achievement achievement, DateTimeOffset unlockedAt)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.UserAchievements.Add(new UserAchievement(userId, achievement, unlockedAt));
        await db.SaveChangesAsync();
    }

    private static async Task<List<AchievementProgressResponse>> GetAchievementsAsync(HttpClient client)
    {
        var response = await client.GetAsync("api/profile/achievements");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<List<AchievementProgressResponse>>(Json))!;
    }

    [Fact]
    public async Task GetAchievements_NoAchievements_ReturnsAllLockedInCheckerOrder()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();

        var achievements = await GetAchievementsAsync(client);

        var expectedOrder = new AchievementChecker().Definitions.Select(d => d.Achievement);
        Assert.Equal(expectedOrder, achievements.Select(a => a.Achievement));
        Assert.All(achievements, a =>
        {
            Assert.False(string.IsNullOrWhiteSpace(a.Name));
            Assert.False(string.IsNullOrWhiteSpace(a.Requirement));
            Assert.Null(a.UnlockedAt);
        });
    }

    [Fact]
    public async Task GetAchievements_SomeUnlocked_ReturnsTheirUnlockDates()
    {
        using var client = await _factory.CreateAuthenticatedClientAsync();
        var userId = GetUserId(client);
        var unlockedAt = _factory.Time.GetUtcNow();

        await UnlockAsync(userId, Achievement.FirstSteps, unlockedAt);
        await UnlockAsync(userId, Achievement.Creator, unlockedAt);

        var achievements = await GetAchievementsAsync(client);

        Assert.Equal(6, achievements.Count);
        foreach (var achievement in achievements)
        {
            if (achievement.Achievement is Achievement.FirstSteps or Achievement.Creator)
            {
                Assert.NotNull(achievement.UnlockedAt);
                // the database keeps microseconds, so a tiny difference is allowed
                Assert.Equal(unlockedAt, achievement.UnlockedAt.Value, TimeSpan.FromMilliseconds(1));
            }
            else
            {
                Assert.Null(achievement.UnlockedAt);
            }
        }
    }

    [Fact]
    public async Task GetAchievements_OtherUsersAchievements_AreNotReturned()
    {
        using var owner = await _factory.CreateAuthenticatedClientAsync();
        using var other = await _factory.CreateAuthenticatedClientAsync();

        await UnlockAsync(GetUserId(owner), Achievement.FirstSteps, _factory.Time.GetUtcNow());

        var achievements = await GetAchievementsAsync(other);

        Assert.All(achievements, a => Assert.Null(a.UnlockedAt));
    }

    [Fact]
    public async Task GetAchievements_WithoutToken_ReturnsUnauthorized()
    {
        using var client = _factory.CreateClient();

        var response = await client.GetAsync("api/profile/achievements");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}