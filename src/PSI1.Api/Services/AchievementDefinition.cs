using PSI1.Api.Models;

namespace PSI1.Api.Services;

// an achievement with the name and requirement text the user sees
public record AchievementDefinition(
    Achievement Achievement,
    string Name,
    string Requirement
);