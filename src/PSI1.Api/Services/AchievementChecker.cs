using PSI1.Api.DTOs;
using PSI1.Api.Models;

namespace PSI1.Api.Services;

// Decides which achievements a user meets from their numbers.
// The names and requirement texts are kept here next to the rules,
// so the client shows the same text everywhere.
public class AchievementChecker
{
    public const int GettingStartedQuizzes = 10;
    public const int OnFireStreak = 3;
    public const int WeekWarriorStreak = 7;

    // Each achievement with the rule that unlocks it.
    private static readonly List<(Achievement Achievement, Func<AchievementStats, bool> IsMet)> Rules =
    [
        (Achievement.FirstSteps, stats => stats.CompletedQuizzes >= 1),
        (Achievement.GettingStarted, stats => stats.CompletedQuizzes >= GettingStartedQuizzes),
        (Achievement.Perfect, stats => stats.HasPerfectQuiz),
        (Achievement.OnFire, stats => stats.CurrentStreak >= OnFireStreak),
        (Achievement.WeekWarrior, stats => stats.CurrentStreak >= WeekWarriorStreak),
        (Achievement.Creator, stats => stats.CreatedQuizzes >= 1)
    ];

    public IReadOnlyList<AchievementDefinition> Definitions { get; } =
    [
        new(Achievement.FirstSteps, "First steps", "Complete your first quiz."),
        new(Achievement.GettingStarted, "Getting started", $"Complete {GettingStartedQuizzes} quizzes."),
        new(Achievement.Perfect, "Perfect", "Complete a quiz without mistakes."),
        new(Achievement.OnFire, "On fire", $"Reach a {OnFireStreak} day streak."),
        new(Achievement.WeekWarrior, "Week warrior", $"Reach a {WeekWarriorStreak} day streak."),
        new(Achievement.Creator, "Creator", "Create your first quiz.")
    ];

    // Every achievement the stats meet, not only new ones.
    // Which ones are new is decided when they are saved, in AchievementService.
    public List<Achievement> Check(AchievementStats stats) =>
        Rules
            .Where(rule => rule.IsMet(stats))
            .Select(rule => rule.Achievement)
            .ToList();
}
