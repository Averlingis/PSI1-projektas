using PSI1.Api.Helpers;

namespace PSI1.Api.Models;

public class UserAchievement
{
    public int Id { get; private set; }
    public int UserId { get; private set; }
    public Achievement Achievement { get; private set; }
    public DateTimeOffset UnlockedAt { get; private set; }

    // Used by EF Core when it loads a row, so loading skips the checks in the public constructor.
    private UserAchievement()
    {
    }

    public UserAchievement(int userId, Achievement achievement, DateTimeOffset unlockedAt)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);

        if (!EnumValues<Achievement>.IsDefined(achievement))
        {
            throw new ArgumentOutOfRangeException(nameof(achievement), "Unknown achievement.");
        }

        // PostgreSQL stores the time in UTC and the database driver rejects any other offset.
        if (unlockedAt.Offset != TimeSpan.Zero)
        {
            throw new ArgumentException("Unlock time must be in UTC.", nameof(unlockedAt));
        }

        UserId = userId;
        Achievement = achievement;
        UnlockedAt = unlockedAt;
    }
}
