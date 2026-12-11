using PSI1.Api.Models;

namespace PSI1.Api.Tests.Models;

public class UserAchievementTests
{
    private static readonly DateTimeOffset UtcNow = new(2026, 12, 2, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Constructor_ValidValues_SetsProperties()
    {
        var achievement = new UserAchievement(userId: 3, Achievement.OnFire, UtcNow);

        Assert.Equal(3, achievement.UserId);
        Assert.Equal(Achievement.OnFire, achievement.Achievement);
        Assert.Equal(UtcNow, achievement.UnlockedAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_UserIdNotPositive_Throws(int userId)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new UserAchievement(userId, Achievement.Perfect, UtcNow));
    }

    [Fact]
    public void Constructor_UnknownAchievement_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new UserAchievement(1, (Achievement)999, UtcNow));
    }

    [Fact]
    public void Constructor_TimeNotInUtc_Throws()
    {
        var localTime = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.FromHours(2));

        Assert.Throws<ArgumentException>(
            () => new UserAchievement(1, Achievement.Creator, localTime));
    }

}
