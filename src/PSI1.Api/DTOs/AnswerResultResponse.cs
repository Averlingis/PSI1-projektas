namespace PSI1.Api.DTOs;

// NewAchievements are the achievements this answer unlocked. Only the answer that completes the quiz can unlock any.
public record AnswerResultResponse(
    bool IsCorrect,
    string CorrectOptionText,
    List<AchievementDefinition> NewAchievements
);
