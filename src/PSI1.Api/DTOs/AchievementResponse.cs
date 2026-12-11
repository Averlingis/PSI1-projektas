using PSI1.Api.Models;

namespace PSI1.Api.DTOs;

// One achievement on the profile page. UnlockedAt is null while it is still locked.
public record AchievementProgressResponse(
    Achievement Achievement,
    string Name,
    string Requirement,
    DateTimeOffset? UnlockedAt
);
