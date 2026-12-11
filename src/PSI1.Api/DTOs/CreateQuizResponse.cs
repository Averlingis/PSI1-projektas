namespace PSI1.Api.DTOs;

// The created quiz together with the achievements its creation unlocked.
public record CreateQuizResponse(
    QuizSummaryResponse Quiz,
    List<AchievementDefinition> NewAchievements
);
