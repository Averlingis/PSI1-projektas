using PSI1.Api.Models;

namespace PSI1.Api.DTOs;

// one achievement for the profile page
public record AchievementProgressResponse(
    Achievement Achievement,
    string Name,
    string Requirement,
    DateTimeOffset? UnlockedAt
);