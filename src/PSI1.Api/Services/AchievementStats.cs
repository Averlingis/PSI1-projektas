namespace PSI1.Api.Services;

// The user's numbers the achievement rules are checked against.
public record AchievementStats(
    int CompletedQuizzes,
    bool HasPerfectQuiz,
    int CurrentStreak,
    int CreatedQuizzes
);
