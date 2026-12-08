using PSI1.Api.Services;

namespace PSI1.Api.DTOs;

public record AnswerResultResponse(
    bool IsCorrect,
    string CorrectOptionText,
    // filled only after the last question of a quiz
    List<AchievementDefinition> NewAchievements
);