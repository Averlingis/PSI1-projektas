using PSI1.Api.Services;

namespace PSI1.Api.DTOs;

// the created quiz together with the achievements its creation unlocked
public record CreateQuizResponse(
    QuizSummaryResponse Quiz,
    List<AchievementDefinition> NewAchievements
);