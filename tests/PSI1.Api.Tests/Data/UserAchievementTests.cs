using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using PSI1.Api.Data;
using PSI1.Api.Models;

namespace PSI1.Api.Tests.Data;

public class UserAchievementsDbTests : IClassFixture<ApiFactory>
{
    private static readonly DateTimeOffset UtcNow = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    private readonly ApiFactory _factory;

    public UserAchievementsDbTests(ApiFactory factory)
    {
        _factory = factory;
    }

    private static async Task<int> AddUserAsync(AppDbContext db)
    {
        var id = Guid.NewGuid().ToString("N");
        var user = new User { Email = $"{id}@test.com", Username = id[..12], PasswordHash = "hash" };

        db.Users.Add(user);
        await db.SaveChangesAsync();

        return user.Id;
    }

    [Fact]
    public async Task Save_Achievement_IsStoredWithTimeAndUser()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userId = await AddUserAsync(db);

        db.UserAchievements.Add(new UserAchievement(userId, Achievement.FirstSteps, UtcNow));
        await db.SaveChangesAsync();

        var saved = await db.UserAchievements.AsNoTracking().SingleAsync(a => a.UserId == userId);
        Assert.Equal(Achievement.FirstSteps, saved.Achievement);
        Assert.Equal(UtcNow, saved.UnlockedAt);
    }

    [Fact]
    public async Task Save_SameAchievementTwiceForOneUser_Throws()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userId = await AddUserAsync(db);
        db.UserAchievements.Add(new UserAchievement(userId, Achievement.Perfect, UtcNow));
        await db.SaveChangesAsync();

        db.UserAchievements.Add(new UserAchievement(userId, Achievement.Perfect, UtcNow.AddHours(1)));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Save_SameAchievementForTwoUsers_IsAllowed()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var firstUserId = await AddUserAsync(db);
        var secondUserId = await AddUserAsync(db);

        db.UserAchievements.Add(new UserAchievement(firstUserId, Achievement.Creator, UtcNow));
        db.UserAchievements.Add(new UserAchievement(secondUserId, Achievement.Creator, UtcNow));

        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Save_UserDoesNotExist_Throws()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        db.UserAchievements.Add(new UserAchievement(userId: int.MaxValue, Achievement.OnFire, UtcNow));

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task DeleteUser_DeletesTheirAchievementsOnly()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var deletedUserId = await AddUserAsync(db);
        var otherUserId = await AddUserAsync(db);
        db.UserAchievements.Add(new UserAchievement(deletedUserId, Achievement.WeekWarrior, UtcNow));
        db.UserAchievements.Add(new UserAchievement(otherUserId, Achievement.WeekWarrior, UtcNow));
        await db.SaveChangesAsync();

        await db.Users.Where(u => u.Id == deletedUserId).ExecuteDeleteAsync();

        Assert.False(await db.UserAchievements.AnyAsync(a => a.UserId == deletedUserId));
        Assert.True(await db.UserAchievements.AnyAsync(a => a.UserId == otherUserId));
    }
}
